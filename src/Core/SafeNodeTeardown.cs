using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Overlay.UiOverlay;

namespace FElvUI.Core;

internal readonly record struct TeardownStats(
    int Roots,
    int VisitedNodes,
    int UnboundKernelTextures,
    int ForcedUnlinks,
    int RemovedObjectRefs,
    int ShutdownVtablesRestored,
    int RebuiltDrawLists,
    int RebuiltCollisions,
    bool IsDestroying);

/// <summary>
/// Deterministic synchronous node-level teardown for FElvUI's owned KamiToolKit subtrees.
/// 1) Before module/texture/KamiToolKit disposal: walks full AtkResNode and AtkComponentNode
///    (Component->UldManager) subtrees, unbinds all procedural KernelTexture* references,
///    restores native StaticVirtualTablePointer immediately when Framework::IsDestroying is true
///    (because KamiToolKit skips manual dispose during shutdown), detaches each root OverlayNode,
///    and removes tracked pointers from KTK_Overlay_* UldManager.Objects->NodeList in-place.
/// 2) After KamiToolKitLibrary.Dispose(): scans live KTK_Overlay_* (index 1..2) via RootNode,
///    UldManager.NodeList, and UldManager.Objects->NodeList for any surviving tracked pointers,
///    unlinks them, restores native StaticVirtualTablePointer, and rebuilds draw/collision lists.
/// </summary>
internal static unsafe class SafeNodeTeardown
{
    private const int MaxSubtreeNodes = 16384;
    private const int MaxUldNodeListScan = 2048;
    private const int MaxUldObjectCount = 64;

    private static readonly string[] SharedOverlayAddonNames =
    [
        "KTK_Overlay_Back",
        "KTK_Overlay_Middle",
        "KTK_Overlay_Higher",
        "KTK_Overlay_Front",
    ];

    public static TeardownStats PrepareModulesForDispose(
        IReadOnlyList<IUiRedrawModule> modules,
        UiTextureLibrary textureLibrary,
        HashSet<nint> trackedNodePtrs,
        IPluginLog log)
    {
        var framework = Framework.Instance();
        bool isDestroying = framework != null && framework->IsDestroying;

        int roots = 0;
        int visitedNodes = 0;
        int unboundTextures = 0;
        int forcedUnlinks = 0;
        int removedObjectRefs = 0;
        int shutdownVtablesRestored = 0;
        var affectedAddons = new HashSet<nint>();
        var stack = new Stack<nint>(256);
        var localVisited = new HashSet<nint>(256);
        var mgr = RaptureAtkUnitManager.Instance();

        foreach (var module in modules)
        {
            OverlayNode? rootOverlay = module.RootOverlayNode;
            if (rootOverlay == null) continue;

            AtkResNode* rootRes = rootOverlay;
            if (rootRes == null) continue;

            roots++;
            if (mgr != null)
            {
                var owner = mgr->GetAddonByNode(rootRes);
                if (owner != null)
                    affectedAddons.Add((nint)owner);
            }

            // Iterative DFS across rootRes, its native child/sibling subtree, and all AtkComponentNode subtrees
            stack.Clear();
            localVisited.Clear();
            stack.Push((nint)rootRes);

            while (stack.Count > 0 && localVisited.Count < MaxSubtreeNodes)
            {
                var curPtr = stack.Pop();
                if (curPtr == 0 || !localVisited.Add(curPtr)) continue;

                trackedNodePtrs.Add(curPtr);
                visitedNodes++;

                AtkResNode* node = (AtkResNode*)curPtr;

                // Unbind procedural KernelTexture* references BEFORE _textureLibrary.Dispose()
                if (node->Type == NodeType.Image)
                {
                    unboundTextures += UnbindProceduralTextures((AtkImageNode*)node, textureLibrary);
                }

                // Walk children, siblings, and AtkComponentNode->Component->UldManager subtrees BEFORE
                // restoring native vtables so node metadata remains intact.
                EnqueueChildAndComponentNodes(node, (nint)rootRes, stack, localVisited, walkNextSibling: true);

                // During game exit, KamiToolKit's NodeBase.Dispose() aborts early because IsDestroying == true.
                // Restore native StaticVirtualTablePointer immediately on every owned node so Framework::Destroy
                // can never re-enter an unloaded AssemblyLoadContext DestructorDetour.
                if (isDestroying)
                {
                    RestoreNativeVirtualTable(node);
                    shutdownVtablesRestored++;
                }
            }

            // Synchronously hide & detach root OverlayNode from KTK_Overlay_*
            try { rootOverlay.IsVisible = false; }
            catch (Exception ex) { log.Warning($"[FElvUI] Hide overlay warning ({module.Id}): {ex.Message}"); }

            try { rootOverlay.DetachNode(); }
            catch (Exception ex) { log.Warning($"[FElvUI] Detach overlay warning ({module.Id}): {ex.Message}"); }

            // Safety check: if still linked in KTK_Overlay_*'s doubly-linked list, unlink synchronously
            if (rootRes->ParentNode != null || rootRes->PrevSiblingNode != null || rootRes->NextSiblingNode != null)
            {
                UnlinkNodeFromSiblings(rootRes);
                forcedUnlinks++;
            }
        }

        // Remove tracked pointers from UldManager.Objects->NodeList in-place (no Malloc/Free during shutdown)
        // and rebuild draw/collision lists on every affected KTK_Overlay_* addon.
        var addonsToRebuild = new HashSet<nint>(affectedAddons);
        if (mgr != null && trackedNodePtrs.Count > 0)
        {
            foreach (var addonName in SharedOverlayAddonNames)
            {
                for (int index = 1; index <= 2; index++)
                {
                    var addon = mgr->GetAddonByName(addonName, index);
                    if (addon == null) continue;

                    int removed = RemoveTrackedNodesFromUldObjectList(&addon->UldManager, trackedNodePtrs);
                    if (removed > 0)
                    {
                        removedObjectRefs += removed;
                        addonsToRebuild.Add((nint)addon);
                    }
                }
            }
        }

        int rebuiltDrawLists = 0;
        int rebuiltCollisions = 0;
        foreach (var addonPtr in addonsToRebuild)
        {
            var addon = (AtkUnitBase*)addonPtr;
            if (addon == null) continue;

            try
            {
                addon->UldManager.UpdateDrawNodeList();
                rebuiltDrawLists++;
            }
            catch (Exception ex)
            {
                log.Warning($"[FElvUI] Draw list rebuild warning during dispose: {ex.Message}");
            }

            if (addon->RootNode != null)
            {
                try
                {
                    addon->UpdateCollisionNodeList(false);
                    rebuiltCollisions++;
                }
                catch (Exception ex)
                {
                    log.Warning($"[FElvUI] Collision rebuild warning during dispose: {ex.Message}");
                }
            }
        }

        var stats = new TeardownStats(
            roots,
            visitedNodes,
            unboundTextures,
            forcedUnlinks,
            removedObjectRefs,
            shutdownVtablesRestored,
            rebuiltDrawLists,
            rebuiltCollisions,
            isDestroying);
        log.Information(
            $"[FElvUI] Pre-dispose node cleanup: isDestroying={stats.IsDestroying} roots={stats.Roots} " +
            $"visited={stats.VisitedNodes} unboundTextures={stats.UnboundKernelTextures} " +
            $"forcedUnlinks={stats.ForcedUnlinks} removedObjectRefs={stats.RemovedObjectRefs} " +
            $"shutdownVtablesRestored={stats.ShutdownVtablesRestored} " +
            $"rebuiltDrawLists={stats.RebuiltDrawLists} rebuiltCollisions={stats.RebuiltCollisions}");
        return stats;
    }

    public static int SanitizeSurvivingOverlayNodes(HashSet<nint> trackedNodePtrs, IPluginLog log)
    {
        if (trackedNodePtrs.Count == 0)
        {
            log.Information("[FElvUI] Post-dispose overlay node scan: tracked=0 survivingSanitized=0 removedObjectRefs=0.");
            return 0;
        }

        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return 0;

        int survivingSanitized = 0;
        int totalRemovedObjectRefs = 0;
        var visited = new HashSet<nint>(512);
        var stack = new Stack<nint>(512);
        var survivors = new HashSet<nint>();

        foreach (var addonName in SharedOverlayAddonNames)
        {
            for (int index = 1; index <= 2; index++)
            {
                var addon = mgr->GetAddonByName(addonName, index);
                if (addon == null) continue;

                visited.Clear();
                stack.Clear();
                survivors.Clear();

                // Seed traversal from all three native UldManager containers:
                // 1) RootNode tree, 2) UldManager.NodeList, 3) UldManager.Objects->NodeList
                if (addon->RootNode != null)
                    stack.Push((nint)addon->RootNode);

                ref var uld = ref addon->UldManager;
                if (uld.NodeList != null && uld.NodeListCount > 0)
                {
                    int nodeCount = Math.Min((int)uld.NodeListCount, MaxUldNodeListScan);
                    for (int i = 0; i < nodeCount; i++)
                    {
                        var ptr = (nint)uld.NodeList[i];
                        if (ptr != 0)
                            stack.Push(ptr);
                    }
                }

                if (uld.Objects != null && uld.ObjectCount > 0)
                {
                    int objCount = Math.Min((int)uld.ObjectCount, MaxUldObjectCount);
                    for (int o = 0; o < objCount; o++)
                    {
                        var obj = &uld.Objects[o];
                        if (obj->NodeList == null || obj->NodeCount == 0) continue;
                        int count = Math.Min((int)obj->NodeCount, MaxUldNodeListScan);
                        for (int k = 0; k < count; k++)
                        {
                            var ptr = (nint)obj->NodeList[k];
                            if (ptr != 0)
                                stack.Push(ptr);
                        }
                    }
                }

                while (stack.Count > 0 && visited.Count < MaxSubtreeNodes)
                {
                    var curPtr = stack.Pop();
                    if (curPtr == 0 || !visited.Add(curPtr)) continue;

                    AtkResNode* node = (AtkResNode*)curPtr;
                    if (trackedNodePtrs.Contains(curPtr))
                    {
                        survivors.Add(curPtr);
                    }

                    // Do not walk NextSiblingNode from arbitrary addon list entries to avoid crossing into other plugins' nodes.
                    EnqueueChildAndComponentNodes(node, curPtr, stack, visited, walkNextSibling: false);
                }

                foreach (var ptr in survivors)
                {
                    AtkResNode* node = (AtkResNode*)ptr;
                    UnlinkNodeFromSiblings(node);
                    RestoreNativeVirtualTable(node);
                    survivingSanitized++;
                }

                int removedRefs = RemoveTrackedNodesFromUldObjectList(&addon->UldManager, trackedNodePtrs);
                totalRemovedObjectRefs += removedRefs;

                if (survivors.Count > 0 || removedRefs > 0)
                {
                    try
                    {
                        addon->UldManager.UpdateDrawNodeList();
                    }
                    catch (Exception ex)
                    {
                        log.Warning($"[FElvUI] Post-dispose draw list rebuild warning ({addonName}#{index}): {ex.Message}");
                    }

                    if (addon->RootNode != null)
                    {
                        try
                        {
                            addon->UpdateCollisionNodeList(false);
                        }
                        catch (Exception ex)
                        {
                            log.Warning($"[FElvUI] Post-dispose collision rebuild warning ({addonName}#{index}): {ex.Message}");
                        }
                    }
                }
            }
        }

        log.Information(
            $"[FElvUI] Post-dispose overlay node scan: tracked={trackedNodePtrs.Count} " +
            $"survivingSanitized={survivingSanitized} removedObjectRefs={totalRemovedObjectRefs}.");
        return survivingSanitized;
    }

    private static void EnqueueChildAndComponentNodes(
        AtkResNode* node,
        nint rootPtr,
        Stack<nint> stack,
        HashSet<nint> visited,
        bool walkNextSibling)
    {
        if (node == null) return;

        // Walk direct children (and their PrevSiblingNode chain)
        AtkResNode* child = node->ChildNode;
        int guard = 0;
        while (child != null && guard++ < 512)
        {
            var cPtr = (nint)child;
            if (!visited.Contains(cPtr))
                stack.Push(cPtr);
            child = child->PrevSiblingNode;
        }

        // Walk NextSiblingNode branch if explicitly allowed and not at the subtree root
        if (walkNextSibling && (nint)node != rootPtr && node->NextSiblingNode != null)
        {
            var nPtr = (nint)node->NextSiblingNode;
            if (!visited.Contains(nPtr))
                stack.Push(nPtr);
        }

        // Descend into AtkComponentNode->Component->UldManager (where OverlayNode / SimpleComponentNode children live)
        if ((uint)node->Type >= (uint)NodeType.Component)
        {
            AtkComponentNode* compNode = (AtkComponentNode*)node;
            if (compNode->Component != null)
            {
                ref var uld = ref compNode->Component->UldManager;

                if (uld.RootNode != null)
                {
                    var rPtr = (nint)uld.RootNode;
                    if (!visited.Contains(rPtr))
                        stack.Push(rPtr);
                }

                if (uld.NodeList != null && uld.NodeListCount > 0)
                {
                    int nodeCount = Math.Min((int)uld.NodeListCount, MaxUldNodeListScan);
                    for (int i = 0; i < nodeCount; i++)
                    {
                        var nPtr = (nint)uld.NodeList[i];
                        if (nPtr != 0 && !visited.Contains(nPtr))
                            stack.Push(nPtr);
                    }
                }

                if (uld.Objects != null && uld.ObjectCount > 0)
                {
                    int objCount = Math.Min((int)uld.ObjectCount, MaxUldObjectCount);
                    for (int o = 0; o < objCount; o++)
                    {
                        var obj = &uld.Objects[o];
                        if (obj->NodeList == null || obj->NodeCount == 0) continue;
                        int count = Math.Min((int)obj->NodeCount, MaxUldNodeListScan);
                        for (int k = 0; k < count; k++)
                        {
                            var nPtr = (nint)obj->NodeList[k];
                            if (nPtr != 0 && !visited.Contains(nPtr))
                                stack.Push(nPtr);
                        }
                    }
                }
            }
        }
    }

    private static int RemoveTrackedNodesFromUldObjectList(AtkUldManager* uld, HashSet<nint> trackedNodePtrs)
    {
        if (uld == null || uld->Objects == null || uld->ObjectCount == 0)
            return 0;

        int removed = 0;
        int objCount = Math.Min((int)uld->ObjectCount, MaxUldObjectCount);
        for (int o = 0; o < objCount; o++)
        {
            var obj = &uld->Objects[o];
            if (obj->NodeList == null || obj->NodeCount == 0 || obj->NodeCount > MaxUldNodeListScan)
                continue;

            int origCount = obj->NodeCount;
            int writeIdx = 0;
            for (int k = 0; k < origCount; k++)
            {
                var entry = obj->NodeList[k];
                var ptr = (nint)entry;
                if (ptr != 0 && trackedNodePtrs.Contains(ptr))
                {
                    removed++;
                    continue;
                }

                obj->NodeList[writeIdx++] = entry;
            }

            if (writeIdx != origCount)
            {
                for (int k = writeIdx; k < origCount; k++)
                    obj->NodeList[k] = null;
                obj->NodeCount = (ushort)writeIdx;
            }
        }

        return removed;
    }

    private static int UnbindProceduralTextures(AtkImageNode* img, UiTextureLibrary textureLibrary)
    {
        if (img == null || img->PartsList == null || img->PartsList->Parts == null)
            return 0;

        int unbound = 0;
        uint count = Math.Min(img->PartsList->PartCount, 64u);
        for (uint p = 0; p < count; p++)
        {
            AtkUldAsset* asset = img->PartsList->Parts[p].UldAsset;
            if (asset == null) continue;

            if (asset->AtkTexture.TextureType == TextureType.KernelTexture &&
                asset->AtkTexture.KernelTexture != null &&
                textureLibrary.ContainsTexture(asset->AtkTexture.KernelTexture))
            {
                asset->AtkTexture.KernelTexture = null;
                asset->AtkTexture.TextureType = 0;
                unbound++;
            }

            if (asset->AtkTexture.Resource != null &&
                asset->AtkTexture.Resource->KernelTextureObject != null &&
                textureLibrary.ContainsTexture(asset->AtkTexture.Resource->KernelTextureObject))
            {
                asset->AtkTexture.Resource->KernelTextureObject = null;
                unbound++;
            }
        }

        return unbound;
    }

    private static void UnlinkNodeFromSiblings(AtkResNode* node)
    {
        if (node == null) return;

        var parent = node->ParentNode;
        var prev = node->PrevSiblingNode;
        var next = node->NextSiblingNode;

        if (prev != null)
            prev->NextSiblingNode = next;
        if (next != null)
            next->PrevSiblingNode = prev;

        if (parent != null)
        {
            if (parent->ChildNode == node)
                parent->ChildNode = prev != null ? prev : next;
            if (parent->ChildCount > 0)
                parent->ChildCount--;
        }

        node->ParentNode = null;
        node->PrevSiblingNode = null;
        node->NextSiblingNode = null;
    }

    private static void RestoreNativeVirtualTable(AtkResNode* node)
    {
        if (node == null) return;

        // Custom / component nodes carry component IDs with (uint)Type >= (uint)NodeType.Component (1000+).
        if ((uint)node->Type >= (uint)NodeType.Component)
        {
            ((AtkComponentNode*)node)->VirtualTable = AtkComponentNode.StaticVirtualTablePointer;
            return;
        }

        switch (node->Type)
        {
            case NodeType.Res:
                node->VirtualTable = AtkResNode.StaticVirtualTablePointer;
                break;
            case NodeType.Image:
                ((AtkImageNode*)node)->VirtualTable = AtkImageNode.StaticVirtualTablePointer;
                break;
            case NodeType.Text:
                ((AtkTextNode*)node)->VirtualTable = AtkTextNode.StaticVirtualTablePointer;
                break;
            case NodeType.NineGrid:
                ((AtkNineGridNode*)node)->VirtualTable = AtkNineGridNode.StaticVirtualTablePointer;
                break;
            case NodeType.Counter:
                ((AtkCounterNode*)node)->VirtualTable = AtkCounterNode.StaticVirtualTablePointer;
                break;
            case NodeType.Collision:
                ((AtkCollisionNode*)node)->VirtualTable = AtkCollisionNode.StaticVirtualTablePointer;
                break;
            case NodeType.Component:
                ((AtkComponentNode*)node)->VirtualTable = AtkComponentNode.StaticVirtualTablePointer;
                break;
            default:
                node->VirtualTable = AtkResNode.StaticVirtualTablePointer;
                break;
        }
    }
}
