// HFDL link and network layer decoding (ICAO Annex 10 Vol. III / ARINC 635), ported from dumphfdl src/spdu.c,
// mpdu.c, lpdu.c, hfnpdu.c, systable.c, util.c and pdu.c. Copyright Tomasz Lemiech (szpajder), GPL-3.0-or-later.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace SDRSharp.HFDL
{
    // Turns one decoded frame into readable text: squitter (SPDU) or media access PDU (MPDU) with its link PDUs
    // (LPDU), network PDUs (HFNPDU) and ACARS. A part it cannot interpret is shown as hex with its type.
    // Keeps the state that spans frames: aircraft IDs assigned at logon, system table parts. UI thread only.
    public sealed class HFDLFormatter
    {
        private const int SpduLength = 66;
        private const int SpduFcsOffset = 64;
        private const int GroundStationStatusCount = 3;
        private const int MaxPropagatingFrequencies = 6;

        private const int LpduUnnumberedData = 0x0D;
        private const int LpduUnnumberedAckedData = 0x1D;
        private const int LpduLogonDenied = 0x2F;
        private const int LpduLogoffRequest = 0x3F;
        private const int LpduLogonResume = 0x4F;
        private const int LpduLogonResumeConfirm = 0x5F;
        private const int LpduLogonRequestNormal = 0x8F;
        private const int LpduLogonConfirm = 0x9F;
        private const int LpduLogonRequestDls = 0xBF;

        private const int HfnpduSystemTable = 0xD0;
        private const int HfnpduPerformanceData = 0xD1;
        private const int HfnpduSystemTableRequest = 0xD2;
        private const int HfnpduFrequencyData = 0xD5;
        private const int HfnpduDelayedEcho = 0xDE;
        private const int HfnpduEnvelopedData = 0xFF;

        private static readonly string[] ChangeNotes = { "None", "Channel down", "Upcoming frequency change", "Ground station down" };
        private static readonly string[] FrequencyChangeCauses = { "First frequency search in this flight leg", "Too many NACKs", "SPDUs no longer received", "HFDL disabled", "GS frequency change", "GS down / channel down", "Poor uplink channel quality", "No change" };

        private readonly GroundStations _stations = new GroundStations();
        private readonly Dictionary<long, int> _aircraft = new Dictionary<long, int>();
        private readonly TextWriterHelper _w = new TextWriterHelper();
        private byte[][] _tableParts;
        private int _tableVersion = -1;
        private long _frequency;

        // Saturating counts since the last Reset, for the display.
        public int GoodFrames { get; private set; }

        public int BadFrames { get; private set; }

        public void ResetCounts()
        {
            GoodFrames = 0;
            BadFrames = 0;
        }

        public string Format(ref FrameRecordHeader header, byte[] data)
        {
            _w.Clear();
            _frequency = header.Frequency;
            var length = header.Length;

            var time = new DateTime(header.UtcTicks, DateTimeKind.Utc);
            var mode = header.Mode;
            var snr = header.SignalLevel - header.NoiseLevel;
            _w.Line(0, "[" + time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC] " +
                (header.Frequency / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " kHz, " +
                HFDLDemodulator.ModeBitRate(mode) + " bps " + (HFDLDemodulator.ModeIsDoubleSlot(mode) ? "double" : "single") + " slot, " +
                "offset " + header.FrequencyError.ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + " Hz, " +
                "SNR " + snr.ToString("0.0", CultureInfo.InvariantCulture) + " dB (signal " + header.SignalLevel.ToString("0.0", CultureInfo.InvariantCulture) +
                " dB, noise " + header.NoiseLevel.ToString("0.0", CultureInfo.InvariantCulture) + " dB re IQ 1.0), " +
                "training " + header.TrainingBitErrors + " / " + header.TrainingBits + " bits wrong");

            var ok = length > 0 && ((data[0] & 1) != 0 ? Mpdu(data, length) : Spdu(data, length));
            if (ok)
            {
                if (GoodFrames < int.MaxValue)
                {
                    GoodFrames++;
                }
            }
            else if (BadFrames < int.MaxValue)
            {
                BadFrames++;
            }
            _w.Line(0, "");
            return _w.ToString();
        }

        #region SPDU

        private bool Spdu(byte[] b, int length)
        {
            if (length < SpduLength || !Crc16.CheckFcs(b, 0, SpduFcsOffset))
            {
                _w.Line(0, "-- Frame check failed (" + length + " octets): not decodable");
                return false;
            }

            var source = b[1] & 0x7F;
            _w.Line(0, "Uplink SPDU (squitter):");
            _w.Line(1, "Src GS: " + _stations.Describe(source));
            _w.Line(1, "Version: " + ((b[0] >> 2) & 3) + "  RLS in use: " + YesNo((b[0] & 2) != 0) + "  ISO 8208 supported: " + YesNo((b[0] & 0x20) != 0));
            _w.Line(1, "Change note: " + ChangeNotes[(b[0] & 0xC0) >> 6]);
            _w.Line(1, "TDMA frame: index " + (b[2] | ((b[3] & 0xF) << 8)) + ", slot offset " + (b[3] >> 4));
            _w.Line(1, "Minimum priority: " + (b[52] & 0xF));
            _w.Line(1, "System table version: " + (b[53] | ((b[54] & 0xF) << 8)));
            _w.Line(1, "Ground station status:");

            var ids = new int[GroundStationStatusCount];
            var sync = new bool[GroundStationStatusCount];
            var freqs = new int[GroundStationStatusCount];
            ids[0] = source;
            sync[0] = (b[1] & 0x80) != 0;
            freqs[0] = b[54] >> 4 | b[55] << 4 | b[56] << 12;
            ids[1] = b[57] & 0x7F;
            sync[1] = (b[57] & 0x80) != 0;
            freqs[1] = b[58] | b[59] << 8 | (b[60] & 0xF) << 16;
            ids[2] = b[60] >> 4 | (b[61] & 0x7) << 4;
            sync[2] = (b[61] & 0x8) != 0;
            freqs[2] = b[61] >> 4 | b[62] << 4 | b[63] << 12;
            for (var i = 0; i < GroundStationStatusCount; i++)
            {
                _w.Line(2, "GS " + _stations.Describe(ids[i]) + ", UTC sync: " + YesNo(sync[i]));
                _w.Line(3, "Frequencies in use: " + _stations.DescribeFrequencies(ids[i], freqs[i]));
            }
            return true;
        }

        #endregion

        #region MPDU

        private bool Mpdu(byte[] b, int length)
        {
            var downlink = (b[0] & 0x2) != 0;
            var aircraftCount = 0;
            var lpduCount = 0;
            int headerLength;
            if (downlink)
            {
                lpduCount = (b[0] >> 2) & 0xF;
                headerLength = 6 + lpduCount;
            }
            else
            {
                aircraftCount = ((b[0] & 0x70) >> 4) + 1;
                headerLength = 2;
                for (var i = 0; i < aircraftCount; i++)
                {
                    if (length < headerLength + 2)
                    {
                        _w.Line(0, "-- Frame too short (" + length + " octets): not decodable");
                        return false;
                    }
                    headerLength += 2 + (b[headerLength + 1] >> 4);
                }
            }
            if (length < headerLength + 2 || !Crc16.CheckFcs(b, 0, headerLength))
            {
                _w.Line(0, "-- Frame check failed (" + length + " octets): not decodable");
                return false;
            }

            var data = headerLength + 2;
            if (downlink)
            {
                var source = b[2];
                var destination = b[1] & 0x7F;
                _w.Line(0, "Downlink MPDU:");
                _w.Line(1, "Src AC: " + DescribeAircraft(source));
                _w.Line(1, "Dst GS: " + _stations.Describe(destination));
                _w.Line(1, "LPDU count: " + lpduCount);
                return LpduList(b, length, 6, data, lpduCount, false, destination, source) >= 0;
            }

            var gs = b[1] & 0x7F;
            _w.Line(0, "Uplink MPDU:");
            _w.Line(1, "Src GS: " + _stations.Describe(gs) + ", UTC sync: " + YesNo((b[1] & 0x80) != 0));
            var pointer = 2;
            for (var i = 0; i < aircraftCount; i++)
            {
                var aircraft = b[pointer];
                var count = (b[pointer + 1] >> 4) & 0xF;
                pointer += 2;
                _w.Line(1, "Dst AC: " + DescribeAircraft(aircraft) + ", LPDU count: " + count);
                var consumed = LpduList(b, length, pointer, data, count, true, gs, aircraft);
                if (consumed < 0)
                {
                    return false;
                }
                pointer += count;
                data += consumed;
            }
            return true;
        }

        // LPDU sizes at b[sizes ..], LPDUs from b[data ..]; returns the octets consumed, -1 when truncated.
        private int LpduList(byte[] b, int length, int sizes, int data, int count, bool uplink, int gs, int aircraft)
        {
            var consumed = 0;
            for (var j = 0; j < count; j++)
            {
                var lpduLength = b[sizes + j] + 1;
                if (data + lpduLength > length)
                {
                    _w.Line(1, "-- LPDU " + (j + 1) + " / " + count + " truncated (" + lpduLength + " octets declared)");
                    return -1;
                }
                Lpdu(b, data, lpduLength, uplink, gs, aircraft);
                data += lpduLength;
                consumed += lpduLength;
            }
            return consumed;
        }

        #endregion

        #region LPDU

        private void Lpdu(byte[] b, int offset, int length, bool uplink, int gs, int aircraft)
        {
            const int indent = 1;
            if (length < 3)
            {
                _w.Line(indent, "-- LPDU too short (" + length + " octets):");
                _w.Hex(indent + 1, b, offset, length);
                return;
            }
            length -= 2;
            if (!Crc16.CheckFcs(b, offset, length))
            {
                _w.Line(indent, "-- LPDU frame check failed (" + (length + 2) + " octets)");
                return;
            }

            _w.Line(indent, (uplink ? "Uplink" : "Downlink") + " LPDU, " + (uplink ? "GS " + _stations.Describe(gs) + " -> AC " + DescribeAircraft(aircraft) : "AC " + DescribeAircraft(aircraft) + " -> GS " + _stations.Describe(gs)) + ":");
            var type = b[offset];
            var inner = indent + 1;
            var consumed = 0;
            switch (type)
            {
                case LpduUnnumberedData:
                    _w.Line(inner, "Type: Unnumbered data");
                    consumed = 1;
                    break;

                case LpduUnnumberedAckedData:
                    _w.Line(inner, "Type: Unnumbered acknowledged data");
                    consumed = 1;
                    break;

                case LpduLogonDenied:
                case LpduLogoffRequest:
                    _w.Line(inner, "Type: " + (type == LpduLogonDenied ? "Logon denied" : "Logoff request"));
                    if (length < 5)
                    {
                        _w.Line(inner, "-- Too short:");
                        _w.Hex(inner + 1, b, offset, length);
                        return;
                    }
                    {
                        var icao = ParseIcao(b, offset + 1);
                        var reason = b[offset + 4];
                        _w.Line(inner + 1, "ICAO: " + icao.ToString("X6", CultureInfo.InvariantCulture));
                        _w.Line(inner + 1, "Reason: " + reason + " (" + (type == LpduLogonDenied ? LogonDeniedReason(reason) : LogoffReason(reason)) + ")");
                        RemoveAircraft(icao);
                    }
                    consumed = 5;
                    break;

                case LpduLogonConfirm:
                case LpduLogonResumeConfirm:
                    _w.Line(inner, "Type: " + (type == LpduLogonConfirm ? "Logon confirm" : "Logon resume confirm"));
                    if (length < 8)
                    {
                        _w.Line(inner, "-- Too short:");
                        _w.Hex(inner + 1, b, offset, length);
                        return;
                    }
                    {
                        var icao = ParseIcao(b, offset + 1);
                        var id = b[offset + 4];
                        _w.Line(inner + 1, "ICAO: " + icao.ToString("X6", CultureInfo.InvariantCulture));
                        _w.Line(inner + 1, "Assigned AC ID: " + id);
                        RemoveAircraft(icao);
                        _aircraft[AircraftKey(id)] = icao;
                    }
                    consumed = 8;
                    break;

                case LpduLogonResume:
                case LpduLogonRequestNormal:
                case LpduLogonRequestDls:
                    _w.Line(inner, "Type: " + (type == LpduLogonResume ? "Logon resume" : type == LpduLogonRequestNormal ? "Logon request (normal)" : "Logon request (DLS)"));
                    if (length < 4)
                    {
                        _w.Line(inner, "-- Too short:");
                        _w.Hex(inner + 1, b, offset, length);
                        return;
                    }
                    _w.Line(inner + 1, "ICAO: " + ParseIcao(b, offset + 1).ToString("X6", CultureInfo.InvariantCulture));
                    consumed = 4;
                    break;

                default:
                    _w.Line(inner, "Type: unknown LPDU type 0x" + type.ToString("X2", CultureInfo.InvariantCulture) + " (" + length + " octets):");
                    _w.Hex(inner + 1, b, offset, length);
                    return;
            }

            if (consumed < length)
            {
                Hfnpdu(b, offset + consumed, length - consumed, uplink, inner);
            }
        }

        private static string LogoffReason(int code)
        {
            switch (code)
            {
                case 1:
                    return "Not within slot boundaries";
                case 2:
                    return "Downlink set in uplink slot";
                case 3:
                    return "RLS protocol error";
                case 4:
                    return "Invalid aircraft ID";
                case 5:
                    return "HFDL ground station subsystem does not support RLS";
                case 6:
                    return "Other";
            }
            return "Reserved";
        }

        private static string LogonDeniedReason(int code)
        {
            switch (code)
            {
                case 1:
                    return "Aircraft ID not available";
                case 2:
                    return "HFDL ground station subsystem does not support RLS";
            }
            return "Reserved";
        }

        #endregion

        #region HFNPDU

        private void Hfnpdu(byte[] b, int offset, int length, bool uplink, int indent)
        {
            if (b[offset] != 0xFF)
            {
                _w.Line(indent, "Unknown protocol (" + length + " octets):");
                _w.Hex(indent + 1, b, offset, length);
                return;
            }
            if (length < 2)
            {
                _w.Line(indent, "-- HFNPDU too short:");
                _w.Hex(indent + 1, b, offset, length);
                return;
            }

            var type = b[offset + 1];
            var inner = indent + 1;
            switch (type)
            {
                case HfnpduSystemTable:
                    _w.Line(indent, "System table (partial):");
                    SystemTable(b, offset, length, inner);
                    break;

                case HfnpduPerformanceData:
                    _w.Line(indent, "Performance data:");
                    PerformanceData(b, offset, length, inner);
                    break;

                case HfnpduSystemTableRequest:
                    _w.Line(indent, "System table request:");
                    if (length < 4)
                    {
                        TooShort(b, offset, length, inner);
                        break;
                    }
                    _w.Line(inner, "Request data: 0x" + (b[offset + 2] | b[offset + 3] << 8).ToString("X4", CultureInfo.InvariantCulture));
                    Remainder(b, offset + 4, length - 4, inner);
                    break;

                case HfnpduFrequencyData:
                    _w.Line(indent, "Frequency data:");
                    FrequencyData(b, offset, length, inner);
                    break;

                case HfnpduDelayedEcho:
                    _w.Line(indent, "Delayed echo (" + (length - 2) + " octets):");
                    if (length > 2)
                    {
                        _w.Hex(inner, b, offset + 2, length - 2);
                    }
                    break;

                case HfnpduEnvelopedData:
                    _w.Line(indent, "Enveloped data:");
                    if (!AcarsFormatter.Format(_w, inner, b, offset + 2, length - 2, uplink))
                    {
                        _w.Line(inner, "Unknown enveloped protocol (" + (length - 2) + " octets):");
                        _w.Hex(inner + 1, b, offset + 2, length - 2);
                    }
                    break;

                default:
                    _w.Line(indent, "Unknown HFNPDU type 0x" + type.ToString("X2", CultureInfo.InvariantCulture) + " (" + length + " octets):");
                    _w.Hex(inner, b, offset, length);
                    break;
            }
        }

        private void TooShort(byte[] b, int offset, int length, int indent)
        {
            _w.Line(indent, "-- Too short (" + length + " octets):");
            _w.Hex(indent + 1, b, offset, length);
        }

        private void Remainder(byte[] b, int offset, int length, int indent)
        {
            if (length > 0)
            {
                _w.Line(indent, "Undecoded remainder (" + length + " octets):");
                _w.Hex(indent + 1, b, offset, length);
            }
        }

        private void FlightPositionTime(byte[] b, int offset, int indent)
        {
            _w.Line(indent, "Flight ID: " + Ascii(b, offset + 2, 6).Trim());
            var latitude = ParseCoordinate(b[offset + 8] | b[offset + 9] << 8 | (b[offset + 10] & 0xF) << 16);
            var longitude = ParseCoordinate((b[offset + 10] & 0xF0) >> 4 | b[offset + 11] << 4 | b[offset + 12] << 12);
            _w.Line(indent, "Position: " + latitude.ToString("0.00000", CultureInfo.InvariantCulture) + " deg, " + longitude.ToString("0.00000", CultureInfo.InvariantCulture) + " deg");
            var seconds = 2 * (b[offset + 13] | b[offset + 14] << 8);
            _w.Line(indent, "Time: " + (seconds / 3600).ToString("00") + ":" + (seconds % 3600 / 60).ToString("00") + ":" + (seconds % 60).ToString("00") + " UTC");
        }

        private void PerformanceData(byte[] b, int offset, int length, int indent)
        {
            const int perfLength = 47;
            if (length < perfLength)
            {
                TooShort(b, offset, length, indent);
                return;
            }
            var p = offset;
            _w.Line(indent, "Version: " + b[p + 15]);
            FlightPositionTime(b, offset, indent);
            _w.Line(indent, "Flight leg: " + b[p + 16]);
            var gs = b[p + 17] & 0x7F;
            _w.Line(indent, "GS: " + _stations.Describe(gs));
            var freqId = b[p + 18];
            _w.Line(indent, "Frequency: " + (freqId < 32 ? _stations.DescribeFrequencies(gs, 1 << freqId) : "#" + freqId));
            _w.Line(indent, "Frequency searches: this leg " + U16(b, p + 21) + ", previous leg " + U16(b, p + 19));
            _w.Line(indent, "HFDL disabled: this leg " + U16(b, p + 25) + " s, previous leg " + U16(b, p + 23) + " s");
            _w.Line(indent, "MPDUs received:             " + Rates(b, p + 27));
            _w.Line(indent, "MPDUs received with errors: " + Rates(b, p + 31));
            _w.Line(indent, "MPDUs transmitted:          " + Rates(b, p + 38));
            _w.Line(indent, "MPDUs delivered:            " + Rates(b, p + 42));
            _w.Line(indent, "SPDUs received: " + U16(b, p + 35) + ", missed: " + b[p + 37]);
            var cause = b[p + 46] & 0xF;
            _w.Line(indent, "Last frequency change cause: " + cause + " (" + (cause < FrequencyChangeCauses.Length ? FrequencyChangeCauses[cause] : "unknown") + ")");
            Remainder(b, offset + perfLength, length - perfLength, indent);
        }

        private static string Rates(byte[] b, int offset)
        {
            return "1800 bps: " + b[offset] + ", 1200 bps: " + b[offset + 1] + ", 600 bps: " + b[offset + 2] + ", 300 bps: " + b[offset + 3];
        }

        private void FrequencyData(byte[] b, int offset, int length, int indent)
        {
            const int minLength = 15;
            const int entryLength = 6;
            if (length < minLength)
            {
                TooShort(b, offset, length, indent);
                return;
            }
            FlightPositionTime(b, offset, indent);
            var consumed = minLength;
            for (var f = 0; f < MaxPropagatingFrequencies; f++)
            {
                var pos = offset + minLength + f * entryLength;
                if (minLength + (f + 1) * entryLength > length)
                {
                    break;
                }
                var gs = b[pos] & 0x7F;
                var heard = b[pos + 1] | b[pos + 2] << 8 | (b[pos + 3] & 0xF) << 16;
                var tuned = (b[pos + 3] & 0xF0) >> 4 | b[pos + 4] << 4 | b[pos + 5] << 12;
                _w.Line(indent, "GS " + _stations.Describe(gs) + ":");
                _w.Line(indent + 1, "Listening on: " + _stations.DescribeFrequencies(gs, tuned));
                _w.Line(indent + 1, "Heard on: " + _stations.DescribeFrequencies(gs, heard));
                consumed += entryLength;
            }
            Remainder(b, offset + consumed, length - consumed, indent);
        }

        // Each part repeats type .. version; the rest of all parts, joined in order, is the table.
        private void SystemTable(byte[] b, int offset, int length, int indent)
        {
            const int partHeaderLength = 5;
            if (length < partHeaderLength)
            {
                TooShort(b, offset, length, indent);
                return;
            }
            var total = (b[offset + 2] >> 4) + 1;
            var index = b[offset + 2] & 0xF;
            var version = b[offset + 3] >> 4 | b[offset + 4] << 4;
            _w.Line(indent, "Version: " + version + ", part " + (index + 1) + " of " + total);
            if (length == partHeaderLength || index >= total)
            {
                return;
            }

            if (_tableParts == null || _tableVersion != version || _tableParts.Length != total)
            {
                _tableParts = new byte[total][];
                _tableVersion = version;
            }
            var part = new byte[length - partHeaderLength];
            Array.Copy(b, offset + partHeaderLength, part, 0, part.Length);
            _tableParts[index] = part;

            var size = 0;
            for (var i = 0; i < total; i++)
            {
                if (_tableParts[i] == null)
                {
                    _w.Line(indent, "Waiting for the other parts to decode the table");
                    return;
                }
                size += _tableParts[i].Length;
            }
            var table = new byte[size];
            var pos = 0;
            for (var i = 0; i < total; i++)
            {
                Array.Copy(_tableParts[i], 0, table, pos, _tableParts[i].Length);
                pos += _tableParts[i].Length;
            }
            _tableParts = null;
            DecodeSystemTable(table, version, indent);
        }

        private void DecodeSystemTable(byte[] t, int version, int indent)
        {
            const int stationMinLength = 8;
            const int maxFrequencies = 20;
            var stations = new List<GroundStations.Station>();
            var pos = 0;
            var lines = new List<string>();
            while (t.Length - pos >= stationMinLength)
            {
                var station = new GroundStations.Station();
                station.Id = t[pos] & 0x7F;
                var utcSync = (t[pos] & 0x80) != 0;
                station.Latitude = ParseCoordinate(t[pos + 1] | t[pos + 2] << 8 | (t[pos + 3] & 0xF) << 16);
                station.Longitude = ParseCoordinate(t[pos + 3] >> 4 | t[pos + 4] << 4 | t[pos + 5] << 12);
                var spduVersion = t[pos + 6] & 7;
                var count = (t[pos + 6] >> 3) & 0x1F;
                if (count > maxFrequencies || pos + stationMinLength - 1 + count * 4 > t.Length)
                {
                    _w.Line(indent, "-- System table version " + version + " not decodable at octet " + pos + ":");
                    _w.Hex(indent + 1, t, 0, t.Length);
                    return;
                }
                station.Frequencies = new double[count];
                var slots = "";
                for (var f = 0; f < count; f++)
                {
                    var p = pos + stationMinLength - 1 + f * 4;
                    var hz = 100 * (t[p] & 0xF) + 1000 * ((t[p] >> 4) & 0xF) + 10000 * (t[p + 1] & 0xF) + 100000 * ((t[p + 1] >> 4) & 0xF) + 1000000 * (t[p + 2] & 0xF) + 10000000 * ((t[p + 2] >> 4) & 0xF);
                    station.Frequencies[f] = hz / 1000.0;
                    slots += (f > 0 ? ", " : "") + station.Frequencies[f].ToString("0.0", CultureInfo.InvariantCulture) + " kHz (slot " + (t[p + 3] & 0xF) + ")";
                }
                lines.Add("GS " + station.Id + ": " + station.Latitude.ToString("0.0000", CultureInfo.InvariantCulture) + " deg, " + station.Longitude.ToString("0.0000", CultureInfo.InvariantCulture) + " deg, UTC sync: " + YesNo(utcSync) + ", squitter version " + spduVersion);
                lines.Add("  " + slots);
                stations.Add(station);
                pos += stationMinLength - 1 + count * 4;
            }

            var applied = _stations.Update(version, stations);
            _w.Line(indent, "System table version " + version + " (complete, " + stations.Count + " stations" + (applied ? ", now in use" : ", not newer than version " + _stations.Version) + "):");
            for (var i = 0; i < lines.Count; i++)
            {
                _w.Line(indent + 1, lines[i]);
            }
        }

        #endregion

        #region Helpers

        private long AircraftKey(int id)
        {
            return _frequency * 256 + id;
        }

        private string DescribeAircraft(int id)
        {
            int icao;
            if (_aircraft.TryGetValue(AircraftKey(id), out icao))
            {
                return id + " (ICAO " + icao.ToString("X6", CultureInfo.InvariantCulture) + ")";
            }
            return id.ToString(CultureInfo.InvariantCulture);
        }

        private void RemoveAircraft(int icao)
        {
            var keys = new List<long>();
            foreach (var entry in _aircraft)
            {
                if (entry.Value == icao)
                {
                    keys.Add(entry.Key);
                }
            }
            for (var i = 0; i < keys.Count; i++)
            {
                _aircraft.Remove(keys[i]);
            }
        }

        // Three octets, each sent least significant bit first.
        private static int ParseIcao(byte[] b, int offset)
        {
            var result = 0;
            for (var i = 0; i < 3; i++)
            {
                result |= ReverseBits(b[offset + i]) << (8 * (2 - i));
            }
            return result;
        }

        private static int ReverseBits(byte b)
        {
            var r = 0;
            for (var i = 0; i < 8; i++)
            {
                r = (r << 1) | ((b >> i) & 1);
            }
            return r;
        }

        // 20-bit two's complement, full scale 180 degrees.
        private static double ParseCoordinate(int c)
        {
            var r = (c << 12) >> 12;
            return r * 180.0 / 0x7FFFF;
        }

        private static int U16(byte[] b, int offset)
        {
            return b[offset] | b[offset + 1] << 8;
        }

        private static string Ascii(byte[] b, int offset, int length)
        {
            var chars = new char[length];
            for (var i = 0; i < length; i++)
            {
                var c = b[offset + i] & 0x7F;
                chars[i] = c >= 0x20 && c < 0x7F ? (char)c : ' ';
            }
            return new string(chars);
        }

        private static string YesNo(bool value)
        {
            return value ? "yes" : "no";
        }

        #endregion
    }
}
