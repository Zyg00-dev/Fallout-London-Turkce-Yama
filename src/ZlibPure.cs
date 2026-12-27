// Pure C# deterministic implementation of zlib 1.3.1 deflate (RFC 1950 / RFC 1951)
// matching standard zlib 1.3.1 compress2() output at levels 6 and 9 byte-for-byte,
// plus RFC 1950 inflate using built-in .NET DeflateStream + Adler-32 verification.
// Zero native DLLs, zero P/Invoke.

using System;
using System.IO;
using System.IO.Compression;

namespace FolonTRKurucu
{
    internal static class ZlibPure
    {
        public static byte[] Decompress(byte[] src, int expectedLen)
        {
            if (src == null || src.Length < 6)
                throw new InvalidDataException("Geçersiz zlib verisi (çok kısa).");
            byte cmf = src[0];
            byte flg = src[1];
            if ((cmf & 0x0F) != 8 || (((cmf << 8) | flg) % 31) != 0)
                throw new InvalidDataException("Geçersiz zlib başlığı.");
            if ((flg & 0x20) != 0)
                throw new InvalidDataException("Önceden tanımlı sözlük desteklenmiyor.");

            byte[] output = new byte[expectedLen];
            using (MemoryStream ms = new MemoryStream(src, 2, src.Length - 6, false))
            using (DeflateStream ds = new DeflateStream(ms, CompressionMode.Decompress, true))
            {
                int total = 0;
                while (total < expectedLen)
                {
                    int n = ds.Read(output, total, expectedLen - total);
                    if (n == 0) break;
                    total += n;
                }
                if (total != expectedLen)
                    throw new InvalidDataException("zlib açma uzunluğu uyuşmadı: " + total + " != " + expectedLen);
            }

            uint expectedAdler = ((uint)src[src.Length - 4] << 24) |
                                 ((uint)src[src.Length - 3] << 16) |
                                 ((uint)src[src.Length - 2] << 8) |
                                 (uint)src[src.Length - 1];
            uint actualAdler = Adler32(output, 0, output.Length);
            if (actualAdler != expectedAdler)
                throw new InvalidDataException("zlib Adler-32 doğrulaması başarısız.");
            return output;
        }

        public static uint Adler32(byte[] data, int offset, int length)
        {
            const uint MOD = 65521;
            uint s1 = 1;
            uint s2 = 0;
            int end = offset + length;
            int i = offset;
            while (i < end)
            {
                int chunkEnd = i + 5552;
                if (chunkEnd > end) chunkEnd = end;
                while (i < chunkEnd)
                {
                    s1 += data[i++];
                    s2 += s1;
                }
                s1 %= MOD;
                s2 %= MOD;
            }
            return (s2 << 16) | s1;
        }

        public static byte[] Compress(byte[] input, int level)
        {
            Zlib131Deflater def = new Zlib131Deflater(level);
            return def.Compress(input);
        }

        private sealed class Zlib131Deflater
        {
            private const int WBits = 15;
            private const int WSize = 1 << WBits; // 32768
            private const int WMask = WSize - 1;
            private const int HashBits = 15; // memLevel=8 -> hash_bits = 8+7 = 15
            private const int HashSize = 1 << HashBits;
            private const int HashMask = HashSize - 1;
            private const int HashShift = (HashBits + MinMatch - 1) / MinMatch; // 5
            private const int MinMatch = 3;
            private const int MaxMatch = 258;
            private const int MinLookahead = MaxMatch + MinMatch + 1; // 262
            private const int MaxDist = WSize - MinLookahead; // 32506
            private const int LitBufSize = 1 << (8 + 6); // 16384 (memLevel=8)
            private const int LengthCodes = 29;
            private const int Literals = 256;
            private const int LCodes = Literals + 1 + LengthCodes; // 286
            private const int DCodes = 30;
            private const int BlCodes = 19;
            private const int HeapSize = 2 * LCodes + 1; // 573
            private const int MaxBits = 15;
            private const int MaxBlBits = 7;
            private const int EndBlock = 256;
            private const int Rep36 = 16;
            private const int Repz310 = 17;
            private const int Repz11138 = 18;

            private static readonly int[] ExtraLBits = {
                0,0,0,0,0,0,0,0,1,1,1,1,2,2,2,2,3,3,3,3,4,4,4,4,5,5,5,5,0
            };
            private static readonly int[] ExtraDBits = {
                0,0,0,0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8,8,9,9,10,10,11,11,12,12,13,13
            };
            private static readonly int[] ExtraBlBits = {
                0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,3,7
            };
            private static readonly byte[] BlOrder = {
                16,17,18,0,8,7,9,6,10,5,11,4,12,3,13,2,14,1,15
            };

            private static readonly ushort[] StaticLTCode = new ushort[LCodes + 2];
            private static readonly byte[] StaticLTLen = new byte[LCodes + 2];
            private static readonly ushort[] StaticDTCode = new ushort[DCodes];
            private static readonly byte[] StaticDTLen = new byte[DCodes];
            private static readonly byte[] DistCode = new byte[512];
            private static readonly byte[] LengthCode = new byte[MaxMatch - MinMatch + 1];
            private static readonly int[] BaseLength = new int[LengthCodes];
            private static readonly int[] BaseDist = new int[DCodes];

            static Zlib131Deflater()
            {
                int length = 0;
                for (int code = 0; code < LengthCodes - 1; code++)
                {
                    BaseLength[code] = length;
                    for (int n = 0; n < (1 << ExtraLBits[code]); n++)
                        LengthCode[length++] = (byte)code;
                }
                LengthCode[length - 1] = (byte)(LengthCodes - 1);

                int dist = 0;
                int code2;
                for (code2 = 0; code2 < 16; code2++)
                {
                    BaseDist[code2] = dist;
                    for (int n = 0; n < (1 << ExtraDBits[code2]); n++)
                        DistCode[dist++] = (byte)code2;
                }
                dist >>= 7;
                for (; code2 < DCodes; code2++)
                {
                    BaseDist[code2] = dist << 7;
                    for (int n = 0; n < (1 << (ExtraDBits[code2] - 7)); n++)
                        DistCode[256 + dist++] = (byte)code2;
                }

                // Static literal/length tree
                ushort[] blCount = new ushort[MaxBits + 1];
                int n2 = 0;
                while (n2 <= 143) { StaticLTLen[n2++] = 8; }
                while (n2 <= 255) { StaticLTLen[n2++] = 9; }
                while (n2 <= 279) { StaticLTLen[n2++] = 7; }
                while (n2 <= 287) { StaticLTLen[n2++] = 8; }
                for (int i = 0; i <= 287; i++) blCount[StaticLTLen[i]]++;
                GenCodesStatic(StaticLTCode, StaticLTLen, LCodes + 1, blCount);

                for (int i = 0; i < DCodes; i++)
                {
                    StaticDTLen[i] = 5;
                    StaticDTCode[i] = (ushort)BiReverse(i, 5);
                }
            }

            private static void GenCodesStatic(ushort[] codes, byte[] lens, int maxCode, ushort[] blCount)
            {
                ushort[] nextCode = new ushort[MaxBits + 1];
                ushort code = 0;
                for (int bits = 1; bits <= MaxBits; bits++)
                {
                    code = (ushort)((code + blCount[bits - 1]) << 1);
                    nextCode[bits] = code;
                }
                for (int n = 0; n <= maxCode; n++)
                {
                    int len = lens[n];
                    if (len == 0) continue;
                    codes[n] = (ushort)BiReverse(nextCode[len]++, len);
                }
            }

            private static int BiReverse(int code, int len)
            {
                int res = 0;
                do
                {
                    res |= code & 1;
                    code >>= 1;
                    res <<= 1;
                } while (--len > 0);
                return res >> 1;
            }

            // Deflater config (matches zlib 1.3.1 deflate.c configuration_table)
            private readonly int _level;
            private readonly int _goodLength;
            private readonly int _maxLazy;
            private readonly int _niceLength;
            private readonly int _maxChain;

            // Sliding window & hash state
            private readonly byte[] _window = new byte[2 * WSize];
            private readonly ushort[] _prev = new ushort[WSize];
            private readonly ushort[] _head = new ushort[HashSize];
            private int _insH;
            private int _blockStart;
            private int _strStart;
            private int _lookahead;
            private int _matchStart;
            private int _prevMatch;
            private int _matchLength;
            private int _prevLength;
            private bool _matchAvailable;

            // Input tracking
            private byte[] _src;
            private int _srcPos;

            // Trees & symbol buffers
            private readonly ushort[] _dynLTreeFreq = new ushort[HeapSize];
            private readonly ushort[] _dynLTreeCode = new ushort[HeapSize];
            private readonly ushort[] _dynDTreeFreq = new ushort[2 * DCodes + 1];
            private readonly ushort[] _dynDTreeCode = new ushort[2 * DCodes + 1];
            private readonly ushort[] _blTreeFreq = new ushort[2 * BlCodes + 1];
            private readonly ushort[] _blTreeCode = new ushort[2 * BlCodes + 1];
            private readonly int[] _heap = new int[2 * LCodes + 1];
            private int _heapLen;
            private int _heapMax;
            private readonly byte[] _depth = new byte[2 * LCodes + 1];
            private readonly ushort[] _blCount = new ushort[MaxBits + 1];
            private readonly byte[] _symLit = new byte[LitBufSize];
            private readonly ushort[] _symDist = new ushort[LitBufSize];
            private int _symNext;
            private int _optLen;
            private int _staticLen;
            private int _lMaxCode;
            private int _dMaxCode;

            // Output bitstream
            private MemoryStream _out;
            private uint _biBuf;
            private int _biValid;

            public Zlib131Deflater(int level)
            {
                _level = level;
                switch (level)
                {
                    case 4: _goodLength = 4; _maxLazy = 4; _niceLength = 16; _maxChain = 16; break;
                    case 5: _goodLength = 8; _maxLazy = 16; _niceLength = 32; _maxChain = 32; break;
                    case 6: _goodLength = 8; _maxLazy = 16; _niceLength = 128; _maxChain = 128; break;
                    case 7: _goodLength = 8; _maxLazy = 32; _niceLength = 128; _maxChain = 256; break;
                    case 8: _goodLength = 32; _maxLazy = 128; _niceLength = 258; _maxChain = 1024; break;
                    case 9: _goodLength = 32; _maxLazy = 258; _niceLength = 258; _maxChain = 4096; break;
                    default: throw new ArgumentOutOfRangeException("level");
                }
            }

            public byte[] Compress(byte[] input)
            {
                _src = input;
                _srcPos = 0;
                _out = new MemoryStream(Math.Max(64, input.Length / 2));

                // Write zlib header (CMF=0x78, FLEVEL based on level)
                uint header = (8u + ((uint)(WBits - 8) << 4)) << 8;
                uint levelFlags = _level >= 8 ? 3u : (_level == 6 ? 2u : 1u);
                header |= (levelFlags << 6);
                header += 31u - (header % 31u);
                _out.WriteByte((byte)(header >> 8));
                _out.WriteByte((byte)(header & 0xFF));

                InitBlock();
                _strStart = 0;
                _blockStart = 0;
                _lookahead = 0;
                _matchLength = MinMatch - 1;
                _prevLength = MinMatch - 1;
                _matchAvailable = false;
                _insH = 0;
                _biBuf = 0;
                _biValid = 0;

                FillWindow();
                if (_lookahead > 0)
                {
                    _insH = _window[0];
                    if (_lookahead > 1)
                        _insH = ((_insH << HashShift) ^ _window[1]) & HashMask;
                }

                DeflateSlowFinish();

                uint adler = Adler32(input, 0, input.Length);
                _out.WriteByte((byte)(adler >> 24));
                _out.WriteByte((byte)(adler >> 16));
                _out.WriteByte((byte)(adler >> 8));
                _out.WriteByte((byte)(adler & 0xFF));
                return _out.ToArray();
            }

            private void FillWindow()
            {
                do
                {
                    int more = (2 * WSize) - _lookahead - _strStart;
                    if (_strStart >= WSize + MaxDist)
                    {
                        Buffer.BlockCopy(_window, WSize, _window, 0, WSize);
                        _matchStart -= WSize;
                        _strStart -= WSize;
                        _blockStart -= WSize;
                        for (int n = 0; n < HashSize; n++)
                        {
                            int m = _head[n];
                            _head[n] = (ushort)(m >= WSize ? m - WSize : 0);
                        }
                        for (int n = 0; n < WSize; n++)
                        {
                            int m = _prev[n];
                            _prev[n] = (ushort)(m >= WSize ? m - WSize : 0);
                        }
                        more += WSize;
                    }
                    int avail = _src.Length - _srcPos;
                    if (avail == 0) break;
                    int toCopy = avail < more ? avail : more;
                    Buffer.BlockCopy(_src, _srcPos, _window, _strStart + _lookahead, toCopy);
                    _srcPos += toCopy;
                    _lookahead += toCopy;

                    // Initialize hash if enough bytes now
                    if (_lookahead >= MinMatch && _strStart == 0 && _insH == 0)
                    {
                        _insH = _window[0];
                        _insH = ((_insH << HashShift) ^ _window[1]) & HashMask;
                    }
                } while (_lookahead < MinLookahead && _srcPos < _src.Length);

                // Zero fill past lookahead for safe hash/match comparisons (matches zlib fill_window)
                int zstart = _strStart + _lookahead;
                int zlen = Math.Min(MinMatch, _window.Length - zstart);
                for (int i = 0; i < zlen; i++) _window[zstart + i] = 0;
            }

            private int InsertString(int str)
            {
                _insH = ((_insH << HashShift) ^ _window[str + (MinMatch - 1)]) & HashMask;
                int matchHead = _head[_insH];
                _prev[str & WMask] = (ushort)matchHead;
                _head[_insH] = (ushort)str;
                return matchHead;
            }

            private int LongestMatch(int curMatch)
            {
                int chainLength = _maxChain;
                int scan = _strStart;
                int bestLen = _prevLength;
                int niceMatch = _niceLength;
                int limit = _strStart > MaxDist ? _strStart - MaxDist : 0;

                if (_prevLength >= _goodLength)
                    chainLength >>= 2;
                if (niceMatch > _lookahead)
                    niceMatch = _lookahead;

                int strend = _strStart + MaxMatch;
                byte scanEnd1 = _window[scan + bestLen - 1];
                byte scanEnd = _window[scan + bestLen];

                do
                {
                    int match = curMatch;
                    if (_window[match + bestLen] != scanEnd ||
                        _window[match + bestLen - 1] != scanEnd1 ||
                        _window[match] != _window[scan] ||
                        _window[++match] != _window[scan + 1])
                    {
                        curMatch = _prev[curMatch & WMask];
                        continue;
                    }

                    int s = scan + 2;
                    match++;
                    while (s < strend && _window[s] == _window[match])
                    {
                        s++;
                        match++;
                    }
                    int len = MaxMatch - (strend - s);
                    if (len > bestLen)
                    {
                        _matchStart = curMatch;
                        bestLen = len;
                        if (len >= niceMatch) break;
                        scanEnd1 = _window[scan + bestLen - 1];
                        scanEnd = _window[scan + bestLen];
                    }
                    curMatch = _prev[curMatch & WMask];
                } while (curMatch > limit && --chainLength != 0);

                return bestLen <= _lookahead ? bestLen : _lookahead;
            }

            private void DeflateSlowFinish()
            {
                while (true)
                {
                    if (_lookahead < MinLookahead)
                    {
                        FillWindow();
                        if (_lookahead == 0) break;
                    }

                    int hashHead = 0;
                    if (_lookahead >= MinMatch)
                        hashHead = InsertString(_strStart);

                    _prevLength = _matchLength;
                    _prevMatch = _matchStart;
                    _matchLength = MinMatch - 1;

                    if (hashHead != 0 && _prevLength < _maxLazy && (_strStart - hashHead) <= MaxDist)
                    {
                        _matchLength = LongestMatch(hashHead);
                        if (_matchLength <= 5 && (_matchLength == MinMatch && (_strStart - _matchStart) > 4096))
                            _matchLength = MinMatch - 1;
                    }

                    if (_prevLength >= MinMatch && _matchLength <= _prevLength)
                    {
                        int maxInsert = _strStart + _lookahead - MinMatch;
                        bool bflush = TallyDist(_strStart - 1 - _prevMatch, _prevLength - MinMatch);

                        _lookahead -= _prevLength - 1;
                        _prevLength -= 2;
                        do
                        {
                            if (++_strStart <= maxInsert)
                                InsertString(_strStart);
                        } while (--_prevLength != 0);
                        _matchAvailable = false;
                        _matchLength = MinMatch - 1;
                        _strStart++;

                        if (bflush)
                        {
                            FlushBlock(false);
                        }
                    }
                    else if (_matchAvailable)
                    {
                        bool bflush = TallyLit(_window[_strStart - 1]);
                        if (bflush)
                            FlushBlock(false);
                        _strStart++;
                        _lookahead--;
                    }
                    else
                    {
                        _matchAvailable = true;
                        _strStart++;
                        _lookahead--;
                    }
                }

                if (_matchAvailable)
                {
                    TallyLit(_window[_strStart - 1]);
                    _matchAvailable = false;
                }
                FlushBlock(true);
            }

            // -------------------- Trees & Bitstream (matches zlib 1.3.1 trees.c) --------------------

            private void InitBlock()
            {
                Array.Clear(_dynLTreeFreq, 0, LCodes);
                Array.Clear(_dynDTreeFreq, 0, DCodes);
                Array.Clear(_blTreeFreq, 0, BlCodes);
                _dynLTreeFreq[EndBlock] = 1;
                _optLen = 0;
                _staticLen = 0;
                _symNext = 0;
            }

            private bool TallyLit(byte c)
            {
                _symDist[_symNext] = 0;
                _symLit[_symNext] = c;
                _symNext++;
                _dynLTreeFreq[c]++;
                return _symNext == LitBufSize - 1;
            }

            private bool TallyDist(int dist, int lc)
            {
                _symDist[_symNext] = (ushort)dist;
                _symLit[_symNext] = (byte)lc;
                _symNext++;

                int d = dist - 1;
                _dynLTreeFreq[LengthCode[lc] + Literals + 1]++;
                _dynDTreeFreq[DCode(d)]++;
                return _symNext == LitBufSize - 1;
            }

            private static int DCode(int dist)
            {
                return dist < 256 ? DistCode[dist] : DistCode[256 + (dist >> 7)];
            }

            private void FlushBlock(bool last)
            {
                int storedLen = _strStart - _blockStart;
                int optLenB, staticLenB;
                int maxBlIndex = 0;

                BuildTree(_dynLTreeFreq, _dynLTreeCode, StaticLTLen, ExtraLBits, Literals + 1, LCodes, MaxBits, out _lMaxCode);
                BuildTree(_dynDTreeFreq, _dynDTreeCode, StaticDTLen, ExtraDBits, 0, DCodes, MaxBits, out _dMaxCode);
                maxBlIndex = BuildBlTree();

                optLenB = (_optLen + 3 + 7) >> 3;
                staticLenB = (_staticLen + 3 + 7) >> 3;
                if (staticLenB <= optLenB) optLenB = staticLenB;

                if (storedLen + 4 <= optLenB && _blockStart >= 0)
                {
                    SendBits((0 << 1) + (last ? 1 : 0), 3);
                    BiWindup();
                    _out.WriteByte((byte)(storedLen & 0xFF));
                    _out.WriteByte((byte)((storedLen >> 8) & 0xFF));
                    int nlen = ~storedLen;
                    _out.WriteByte((byte)(nlen & 0xFF));
                    _out.WriteByte((byte)((nlen >> 8) & 0xFF));
                    _out.Write(_window, _blockStart, storedLen);
                }
                else if (staticLenB == optLenB)
                {
                    SendBits((1 << 1) + (last ? 1 : 0), 3);
                    CompressBlock(StaticLTCode, StaticLTLen, StaticDTCode, StaticDTLen);
                }
                else
                {
                    SendBits((2 << 1) + (last ? 1 : 0), 3);
                    SendAllTrees(_lMaxCode + 1, _dMaxCode + 1, maxBlIndex + 1);
                    CompressBlockDyn();
                }

                InitBlock();
                if (last) BiWindup();
                _blockStart = _strStart;
            }

            private bool Smaller(ushort[] freq, int n, int m)
            {
                return freq[n] < freq[m] || (freq[n] == freq[m] && _depth[n] <= _depth[m]);
            }

            private void PqDownHeap(ushort[] freq, int k)
            {
                int v = _heap[k];
                int j = k << 1;
                while (j <= _heapLen)
                {
                    if (j < _heapLen && Smaller(freq, _heap[j + 1], _heap[j]))
                        j++;
                    if (Smaller(freq, v, _heap[j]))
                        break;
                    _heap[k] = _heap[j];
                    k = j;
                    j <<= 1;
                }
                _heap[k] = v;
            }

            private void BuildTree(ushort[] freq, ushort[] codeOrLen, byte[] staticLen, int[] extraBits, int extraBase, int elems, int maxLength, out int maxCode)
            {
                // codeOrLen initially stores Dad/Len during build, then final Len is kept in freq[]? Wait:
                // Let's keep separate len array? In zlib ct_data has (fc=freq/code, dl=dad/len).
                // Let's mirror zlib EXACTLY: freq[] holds freq -> then code; codeOrLen[] holds dad -> then len!
                int mCode = -1;
                _heapLen = 0;
                _heapMax = HeapSize;

                for (int n = 0; n < elems; n++)
                {
                    if (freq[n] != 0)
                    {
                        _heap[++_heapLen] = mCode = n;
                        _depth[n] = 0;
                    }
                    else
                    {
                        codeOrLen[n] = 0;
                    }
                }

                while (_heapLen < 2)
                {
                    int node = _heap[++_heapLen] = (mCode < 2 ? ++mCode : 0);
                    freq[node] = 1;
                    _depth[node] = 0;
                    _optLen--;
                    if (staticLen != null)
                        _staticLen -= staticLen[node];
                }
                maxCode = mCode;

                for (int n = _heapLen / 2; n >= 1; n--)
                    PqDownHeap(freq, n);

                int nextNode = elems;
                do
                {
                    int n = _heap[1];
                    _heap[1] = _heap[_heapLen--];
                    PqDownHeap(freq, 1);
                    int m = _heap[1];

                    _heap[--_heapMax] = n;
                    _heap[--_heapMax] = m;

                    freq[nextNode] = (ushort)(freq[n] + freq[m]);
                    _depth[nextNode] = (byte)(Math.Max(_depth[n], _depth[m]) + 1);
                    codeOrLen[n] = codeOrLen[m] = (ushort)nextNode;
                    _heap[1] = nextNode++;
                    PqDownHeap(freq, 1);
                } while (_heapLen >= 2);

                _heap[--_heapMax] = _heap[1];

                // gen_bitlen
                GenBitlen(freq, codeOrLen, staticLen, extraBits, extraBase, maxCode, maxLength);

                // gen_codes (writes codes into freq[] and keeps lens in codeOrLen[])
                GenCodes(freq, codeOrLen, maxCode);
            }

            private void GenBitlen(ushort[] freq, ushort[] dadLen, byte[] staticLen, int[] extraBits, int extraBase, int maxCode, int maxLength)
            {
                int overflow = 0;
                for (int bits = 0; bits <= MaxBits; bits++) _blCount[bits] = 0;

                dadLen[_heap[_heapMax]] = 0;
                for (int h = _heapMax + 1; h < HeapSize; h++)
                {
                    int n = _heap[h];
                    int bits = dadLen[dadLen[n]] + 1;
                    if (bits > maxLength) { bits = maxLength; overflow++; }
                    dadLen[n] = (ushort)bits;
                    if (n > maxCode) continue;

                    _blCount[bits]++;
                    int xbits = 0;
                    if (n >= extraBase) xbits = extraBits[n - extraBase];
                    ushort f = freq[n];
                    _optLen += f * (bits + xbits);
                    if (staticLen != null)
                        _staticLen += f * (staticLen[n] + xbits);
                }

                if (overflow == 0) return;

                do
                {
                    int bits = maxLength - 1;
                    while (_blCount[bits] == 0) bits--;
                    _blCount[bits]--;
                    _blCount[bits + 1] += 2;
                    _blCount[maxLength]--;
                    overflow -= 2;
                } while (overflow > 0);

                int hIdx = HeapSize;
                for (int bits = maxLength; bits != 0; bits--)
                {
                    int n = _blCount[bits];
                    while (n != 0)
                    {
                        int m = _heap[--hIdx];
                        if (m > maxCode) continue;
                        if (dadLen[m] != bits)
                        {
                            _optLen += (bits - dadLen[m]) * freq[m];
                            dadLen[m] = (ushort)bits;
                        }
                        n--;
                    }
                }
            }

            private void GenCodes(ushort[] codes, ushort[] lens, int maxCode)
            {
                ushort[] nextCode = new ushort[MaxBits + 1];
                ushort code = 0;
                for (int bits = 1; bits <= MaxBits; bits++)
                {
                    code = (ushort)((code + _blCount[bits - 1]) << 1);
                    nextCode[bits] = code;
                }
                for (int n = 0; n <= maxCode; n++)
                {
                    int len = lens[n];
                    if (len == 0) continue;
                    codes[n] = (ushort)BiReverse(nextCode[len]++, len);
                }
            }

            private void ScanTree(ushort[] lens, int maxCode)
            {
                int prevLen = -1;
                int nextLen = lens[0];
                int count = 0;
                int maxCount = 7;
                int minCount = 4;
                if (nextLen == 0) { maxCount = 138; minCount = 3; }
                lens[maxCode + 1] = 0xFFFF;

                for (int n = 0; n <= maxCode; n++)
                {
                    int curLen = nextLen;
                    nextLen = lens[n + 1];
                    if (++count < maxCount && curLen == nextLen)
                        continue;
                    if (count < minCount)
                        _blTreeFreq[curLen] += (ushort)count;
                    else if (curLen != 0)
                    {
                        if (curLen != prevLen) _blTreeFreq[curLen]++;
                        _blTreeFreq[Rep36]++;
                    }
                    else if (count <= 10)
                        _blTreeFreq[Repz310]++;
                    else
                        _blTreeFreq[Repz11138]++;

                    count = 0;
                    prevLen = curLen;
                    if (nextLen == 0) { maxCount = 138; minCount = 3; }
                    else if (curLen == nextLen) { maxCount = 6; minCount = 3; }
                    else { maxCount = 7; minCount = 4; }
                }
            }

            private int BuildBlTree()
            {
                ScanTree(_dynLTreeCode, _lMaxCode);
                ScanTree(_dynDTreeCode, _dMaxCode);
                int blMax;
                BuildTree(_blTreeFreq, _blTreeCode, null, ExtraBlBits, 0, BlCodes, MaxBlBits, out blMax);
                int maxBlIndex;
                for (maxBlIndex = BlCodes - 1; maxBlIndex >= 3; maxBlIndex--)
                {
                    if (_blTreeCode[BlOrder[maxBlIndex]] != 0) break;
                }
                _optLen += 3 * (maxBlIndex + 1) + 5 + 5 + 4;
                return maxBlIndex;
            }

            private void SendTree(ushort[] lens, int maxCode)
            {
                int prevLen = -1;
                int nextLen = lens[0];
                int count = 0;
                int maxCount = 7;
                int minCount = 4;
                if (nextLen == 0) { maxCount = 138; minCount = 3; }

                for (int n = 0; n <= maxCode; n++)
                {
                    int curLen = nextLen;
                    nextLen = lens[n + 1];
                    if (++count < maxCount && curLen == nextLen)
                        continue;
                    if (count < minCount)
                    {
                        do { SendBits(_blTreeFreq[curLen], _blTreeCode[curLen]); } while (--count != 0);
                    }
                    else if (curLen != 0)
                    {
                        if (curLen != prevLen) { SendBits(_blTreeFreq[curLen], _blTreeCode[curLen]); count--; }
                        SendBits(_blTreeFreq[Rep36], _blTreeCode[Rep36]);
                        SendBits(count - 3, 2);
                    }
                    else if (count <= 10)
                    {
                        SendBits(_blTreeFreq[Repz310], _blTreeCode[Repz310]);
                        SendBits(count - 3, 3);
                    }
                    else
                    {
                        SendBits(_blTreeFreq[Repz11138], _blTreeCode[Repz11138]);
                        SendBits(count - 11, 7);
                    }
                    count = 0;
                    prevLen = curLen;
                    if (nextLen == 0) { maxCount = 138; minCount = 3; }
                    else if (curLen == nextLen) { maxCount = 6; minCount = 3; }
                    else { maxCount = 7; minCount = 4; }
                }
            }

            private void SendAllTrees(int lcodes, int dcodes, int blcodes)
            {
                SendBits(lcodes - 257, 5);
                SendBits(dcodes - 1, 5);
                SendBits(blcodes - 4, 4);
                for (int rank = 0; rank < blcodes; rank++)
                    SendBits(_blTreeCode[BlOrder[rank]], 3);
                SendTree(_dynLTreeCode, lcodes - 1);
                SendTree(_dynDTreeCode, dcodes - 1);
            }

            private void CompressBlock(ushort[] lCode, byte[] lLen, ushort[] dCode, byte[] dLen)
            {
                for (int i = 0; i < _symNext; i++)
                {
                    int dist = _symDist[i];
                    int lc = _symLit[i];
                    if (dist == 0)
                    {
                        SendBits(lCode[lc], lLen[lc]);
                    }
                    else
                    {
                        int code = LengthCode[lc];
                        SendBits(lCode[code + Literals + 1], lLen[code + Literals + 1]);
                        int extra = ExtraLBits[code];
                        if (extra != 0) SendBits(lc - BaseLength[code], extra);
                        dist--;
                        code = DCode(dist);
                        SendBits(dCode[code], dLen[code]);
                        extra = ExtraDBits[code];
                        if (extra != 0) SendBits(dist - BaseDist[code], extra);
                    }
                }
                SendBits(lCode[EndBlock], lLen[EndBlock]);
            }

            private void CompressBlockDyn()
            {
                for (int i = 0; i < _symNext; i++)
                {
                    int dist = _symDist[i];
                    int lc = _symLit[i];
                    if (dist == 0)
                    {
                        SendBits(_dynLTreeFreq[lc], _dynLTreeCode[lc]);
                    }
                    else
                    {
                        int code = LengthCode[lc];
                        SendBits(_dynLTreeFreq[code + Literals + 1], _dynLTreeCode[code + Literals + 1]);
                        int extra = ExtraLBits[code];
                        if (extra != 0) SendBits(lc - BaseLength[code], extra);
                        dist--;
                        code = DCode(dist);
                        SendBits(_dynDTreeFreq[code], _dynDTreeCode[code]);
                        extra = ExtraDBits[code];
                        if (extra != 0) SendBits(dist - BaseDist[code], extra);
                    }
                }
                SendBits(_dynLTreeFreq[EndBlock], _dynLTreeCode[EndBlock]);
            }

            private void SendBits(int value, int length)
            {
                _biBuf |= (uint)value << _biValid;
                _biValid += length;
                while (_biValid >= 8)
                {
                    _out.WriteByte((byte)(_biBuf & 0xFF));
                    _biBuf >>= 8;
                    _biValid -= 8;
                }
            }

            private void BiWindup()
            {
                if (_biValid > 0)
                {
                    _out.WriteByte((byte)(_biBuf & 0xFF));
                    _biBuf = 0;
                    _biValid = 0;
                }
            }
        }
    }
}
