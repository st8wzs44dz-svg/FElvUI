using System;
using System.Collections.Generic;
using System.Text;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;

namespace FElvUI.Core;

/// <summary>
/// Authoritative reader for FFXIV enemy target letters (A..Z boxed special-font glyphs).
/// Note: In FFXIVClientStructs, NamePlateStringArray.Letter (+0x4B0) is misnamed — it is actually
/// Dalamud's StatusPrefix (player online status icons). The real enemy letter lives in
/// NamePlateStringArray.Target (+0x640, Dalamud TargetSuffix), indexed by ActiveNamePlate loop index i.
/// </summary>
internal static unsafe class NativeTargetLetterHelper
{
    private const int MaxScanBytes = 192;

    /// <summary>
    /// Decodes an FFXIV SeString payload starting at index <paramref name="idx"/> (pointing to 0x02)
    /// and returns the index of the LAST byte belonging to that payload (so the caller's for-loop i++ lands right after it).
    /// Guards all accesses strictly against <paramref name="maxLen"/> and null terminator.
    /// </summary>
    private static int SkipSePayload(byte* ptr, int idx, int maxLen)
    {
        // Format: 0x02 <typeByte> <packedLen> <payloadBytes...> [0x03]
        int pos = idx + 1;
        if (pos >= maxLen || ptr[pos] == 0) return idx;
        pos++; // skip payload type byte
        if (pos >= maxLen || ptr[pos] == 0) return pos - 1;

        byte marker = ptr[pos++];
        int payloadLen = -1;
        if (marker is >= 0x01 and < 0xF0)
        {
            payloadLen = marker - 1;
        }
        else if (marker is >= 0xF0 and <= 0xFE)
        {
            int val = 0;
            bool ok = true;
            if ((marker & 0x08) != 0)
            {
                if (pos >= maxLen) ok = false;
                else val = (val << 8) | ptr[pos++];
            }
            if (ok && (marker & 0x04) != 0)
            {
                if (pos >= maxLen) ok = false;
                else val = (val << 8) | ptr[pos++];
            }
            if (ok && (marker & 0x02) != 0)
            {
                if (pos >= maxLen) ok = false;
                else val = (val << 8) | ptr[pos++];
            }
            if (ok && (marker & 0x01) != 0)
            {
                if (pos >= maxLen) ok = false;
                else val = (val << 8) | ptr[pos++];
            }
            if (ok) payloadLen = val;
        }
        else if (marker == 0xFF)
        {
            payloadLen = 0;
        }

        if (payloadLen >= 0 && pos + payloadLen <= maxLen)
        {
            int end = pos + payloadLen;
            // Consume trailing 0x03 if present
            if (end < maxLen && ptr[end] == 0x03)
                return end;
            return end - 1;
        }

        // Fallback scan for 0x03 if payload header appears malformed
        int scan = idx + 1;
        while (scan < maxLen && ptr[scan] != 0 && ptr[scan] != 0x03)
            scan++;
        return scan;
    }

    public static void ExtractLetterAndCleanName(
        byte* ptr,
        List<byte> cleanBuf,
        bool acceptPlainAsciiSingleLetter,
        out string letter,
        out string cleanName)
    {
        letter = string.Empty;
        cleanName = string.Empty;
        cleanBuf.Clear();
        if (ptr == null) return;

        for (int i = 0; i < MaxScanBytes && ptr[i] != 0; i++)
        {
            byte b = ptr[i];
            if (b == 0x02)
            {
                i = SkipSePayload(ptr, i, MaxScanBytes);
                continue;
            }

            // Detect UTF-8 3-byte FFXIV SeIconChar.BoxedLetterA..Z (U+E071..U+E08A: EE 81 B1 .. EE 82 8A)
            if (b == 0xEE && i + 2 < MaxScanBytes && ptr[i + 1] != 0 && ptr[i + 2] != 0)
            {
                int cp = ((b & 0x0F) << 12) | ((ptr[i + 1] & 0x3F) << 6) | (ptr[i + 2] & 0x3F);
                if (cp is >= 0xE071 and <= 0xE08A)
                {
                    if (string.IsNullOrEmpty(letter))
                        letter = ((char)('A' + (cp - 0xE071))).ToString();
                    i += 2;
                    continue;
                }
            }

            // Detect UTF-8 3-byte fullwidth Latin uppercase Ａ..Ｚ (U+FF21..U+FF3A: EF BC A1 .. EF BC BA)
            if (acceptPlainAsciiSingleLetter && b == 0xEF && i + 2 < MaxScanBytes && ptr[i + 1] != 0 && ptr[i + 2] != 0)
            {
                int cp = ((b & 0x0F) << 12) | ((ptr[i + 1] & 0x3F) << 6) | (ptr[i + 2] & 0x3F);
                if (cp is >= 0xFF21 and <= 0xFF3A)
                {
                    if (string.IsNullOrEmpty(letter))
                        letter = ((char)('A' + (cp - 0xFF21))).ToString();
                    i += 2;
                    continue;
                }
            }

            cleanBuf.Add(b);
        }

        if (cleanBuf.Count > 0)
        {
            cleanName = Encoding.UTF8.GetString(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(cleanBuf)).Trim();
            if (acceptPlainAsciiSingleLetter && string.IsNullOrEmpty(letter) && cleanName.Length == 1)
            {
                char c = cleanName[0];
                if (c is >= 'A' and <= 'Z')
                    letter = cleanName;
                else if (c is >= 'a' and <= 'z')
                    letter = char.ToUpperInvariant(c).ToString();
            }
        }
    }

    public static string ExtractBoxedLetterOnly(byte* ptr, bool acceptPlainAsciiSingleLetter)
    {
        if (ptr == null) return string.Empty;

        int asciiCandidate = -1;
        int visibleCount = 0;

        for (int i = 0; i < MaxScanBytes && ptr[i] != 0; i++)
        {
            byte b = ptr[i];
            if (b == 0x02)
            {
                i = SkipSePayload(ptr, i, MaxScanBytes);
                continue;
            }

            // UTF-8 3-byte FFXIV SeIconChar.BoxedLetterA..Z (U+E071..U+E08A)
            if (b == 0xEE && i + 2 < MaxScanBytes && ptr[i + 1] != 0 && ptr[i + 2] != 0)
            {
                int cp = ((b & 0x0F) << 12) | ((ptr[i + 1] & 0x3F) << 6) | (ptr[i + 2] & 0x3F);
                if (cp is >= 0xE071 and <= 0xE08A)
                    return ((char)('A' + (cp - 0xE071))).ToString();
                visibleCount++;
                i += 2;
                continue;
            }

            // UTF-8 3-byte fullwidth Latin uppercase Ａ..Ｚ (U+FF21..U+FF3A)
            if (acceptPlainAsciiSingleLetter && b == 0xEF && i + 2 < MaxScanBytes && ptr[i + 1] != 0 && ptr[i + 2] != 0)
            {
                int cp = ((b & 0x0F) << 12) | ((ptr[i + 1] & 0x3F) << 6) | (ptr[i + 2] & 0x3F);
                if (cp is >= 0xFF21 and <= 0xFF3A)
                    return ((char)('A' + (cp - 0xFF21))).ToString();
                visibleCount++;
                i += 2;
                continue;
            }

            if (b <= 0x20 || b == 0x03)
                continue;

            if (acceptPlainAsciiSingleLetter && ((b >= 'A' && b <= 'Z') || (b >= 'a' && b <= 'z')))
            {
                if (visibleCount == 0)
                    asciiCandidate = b >= 'a' ? (b - 32) : b;
                visibleCount++;
            }
            else
            {
                visibleCount++;
            }
        }

        if (acceptPlainAsciiSingleLetter && visibleCount == 1 && asciiCandidate is >= 'A' and <= 'Z')
            return ((char)asciiCandidate).ToString();

        return string.Empty;
    }

    public static void PopulateNamePlateLetterMap(
        Dictionary<uint, string> map,
        Dictionary<uint, string> stickyCache,
        ushort territoryId,
        ref ushort lastTerritoryId)
    {
        if (territoryId != lastTerritoryId || stickyCache.Count > 256)
        {
            stickyCache.Clear();
            lastTerritoryId = territoryId;
        }

        map.Clear();
        var npNum = NamePlateNumberArray.Instance();
        var npStr = NamePlateStringArray.Instance();
        if (npNum == null || npStr == null) return;

        var objData = npNum->ObjectData;
        var targets = npStr->Target;
        var names = npStr->Name;
        var legacyLetters = npStr->Letter;
        int npCount = Math.Clamp(npNum->ActiveNamePlateCount, 0, Math.Min(objData.Length, targets.Length));

        for (int i = 0; i < npCount; i++)
        {
            uint eid = objData[i].EntityId;
            if (eid == 0) continue;

            string lStr = string.Empty;

            // Priority 1: NamePlateStringArray.Target (actual Dalamud TargetSuffix, slot 200+i)
            if (targets[i].HasValue)
                lStr = ExtractBoxedLetterOnly(targets[i].Value, acceptPlainAsciiSingleLetter: true);

            // Priority 2: NamePlateStringArray.Name
            if (string.IsNullOrEmpty(lStr) && (uint)i < (uint)names.Length && names[i].HasValue)
                lStr = ExtractBoxedLetterOnly(names[i].Value, acceptPlainAsciiSingleLetter: false);

            // Priority 3: NamePlateStringArray.Letter (StatusPrefix, defensive fallback)
            if (string.IsNullOrEmpty(lStr) && (uint)i < (uint)legacyLetters.Length && legacyLetters[i].HasValue)
                lStr = ExtractBoxedLetterOnly(legacyLetters[i].Value, acceptPlainAsciiSingleLetter: false);

            if (!string.IsNullOrEmpty(lStr))
            {
                map[eid] = lStr;
                stickyCache[eid] = lStr;
            }
        }
    }

    public static string TryReadAddonEnemyListButtonLetter(int rowIndex)
    {
        if ((uint)rowIndex >= 8) return string.Empty;

        var mgr = RaptureAtkUnitManager.Instance();
        if (mgr == null) return string.Empty;

        var addon = (AddonEnemyList*)mgr->GetAddonByName("_EnemyList", 1);
        if (addon == null || addon->EnemyOneComponent == null) return string.Empty;

        var btn = addon->EnemyOneComponent[rowIndex];
        if (btn == null || btn->ButtonTextNode == null) return string.Empty;

        byte* strPtr = btn->ButtonTextNode->NodeText.StringPtr.Value;
        return ExtractBoxedLetterOnly(strPtr, acceptPlainAsciiSingleLetter: false);
    }

    public static string FormatHexPreview(byte* ptr, int maxBytes = 24)
    {
        if (ptr == null) return "<null>";
        var sb = new StringBuilder(maxBytes * 3);
        int i = 0;
        for (; i < maxBytes && ptr[i] != 0; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(ptr[i].ToString("X2"));
        }
        if (i == 0) return "<empty>";
        if (i >= maxBytes && ptr[i] != 0) sb.Append(" ...");
        return sb.ToString();
    }
}
