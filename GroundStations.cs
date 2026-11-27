using System;
using System.Collections.Generic;
using System.Globalization;

namespace SDRSharp.HFDL
{
    // HFDL ground stations: ID, name and frequency list (kHz). Frequency indexes in squitters and performance data
    // count into this list. Starts from the system table version 52 shipped with dumphfdl (etc\systable.conf) and is
    // replaced, station by station, by a complete system table received over the air. UI thread only.
    public sealed class GroundStations
    {
        public const int BuiltInVersion = 52;

        private readonly Dictionary<int, Station> _stations = new Dictionary<int, Station>();
        private int _version = BuiltInVersion;

        public sealed class Station
        {
            public int Id { get; set; }

            public string Name { get; set; }

            public double Latitude { get; set; }

            public double Longitude { get; set; }

            public double[] Frequencies { get; set; } // kHz
        }

        public GroundStations()
        {
            Add(1, "San Francisco, California", 38.384587, -121.759647, 21934.0, 17919.0, 13276.0, 11327.0, 10081.0, 8927.0, 6559.0, 5508.0);
            Add(2, "Molokai, Hawaii", 21.184428, -157.186846, 21937.0, 17919.0, 13324.0, 13312.0, 13276.0, 11348.0, 11312.0, 10027.0, 8936.0, 8912.0, 6565.0, 5514.0);
            Add(3, "Reykjavik, Iceland", 63.847168, -22.455754, 17985.0, 15025.0, 11184.0, 8977.0, 6712.0, 5720.0, 3900.0);
            Add(4, "Riverhead, New York", 40.881922, -72.63762, 21931.0, 17919.0, 13276.0, 11387.0, 8912.0, 6661.0, 5652.0);
            Add(5, "Auckland, New Zealand", -37.015757, 174.809637, 17916.0, 13351.0, 10084.0, 8921.0, 6535.0, 5583.0);
            Add(6, "Hat Yai, Thailand", 6.937536, 100.388451, 21949.0, 17928.0, 13270.0, 10066.0, 8825.0, 6535.0, 5655.0);
            Add(7, "Shannon, Ireland", 52.744089, -8.926752, 11384.0, 10081.0, 8942.0, 8843.0, 6532.0, 5547.0, 3455.0, 2998.0);
            Add(8, "Johannesburg, South Africa", -26.129658, 28.206078, 21949.0, 17922.0, 13321.0, 11321.0, 8834.0, 5529.0, 4681.0, 3016.0);
            Add(9, "Barrow, Alaska", 71.25849, -156.577447, 21937.0, 21928.0, 17934.0, 17919.0, 11354.0, 10093.0, 10027.0, 8936.0, 8927.0, 6646.0, 5544.0, 5538.0, 5529.0, 4687.0, 4654.0, 3497.0, 3007.0, 2992.0, 2944.0);
            Add(10, "Muan, South Korea", 35.032377, 126.238644, 21931.0, 17958.0, 13342.0, 10060.0, 8939.0, 6619.0, 5502.0, 2941.0);
            Add(11, "Albrook, Panama", 9.084681, -79.373969, 17901.0, 13264.0, 10063.0, 8894.0, 6589.0, 5589.0);
            Add(13, "Santa Cruz, Bolivia", -17.671199, -63.157088, 21997.0, 17916.0, 13315.0, 11318.0, 8957.0, 6628.0, 4660.0);
            Add(14, "Krasnoyarsk, Russia", 56.152603, 92.583337, 21990.0, 17912.0, 13321.0, 10087.0, 8886.0, 6596.0, 5622.0);
            Add(15, "Al Muharraq, Bahrain", 26.308529, 50.472318, 21982.0, 17967.0, 13312.0, 10030.0, 8885.0, 6646.0, 5544.0, 2986.0);
            Add(16, "Agana, Guam", 13.488833, 144.828233, 21928.0, 17919.0, 13312.0, 11306.0, 8927.0, 6652.0, 5451.0);
            Add(17, "Canarias, Spain", 27.960945, -15.405608, 21955.0, 17928.0, 13303.0, 11348.0, 8948.0, 6529.0);
        }

        public int Version => _version;

        private void Add(int id, string name, double latitude, double longitude, params double[] frequencies)
        {
            var station = new Station();
            station.Id = id;
            station.Name = name;
            station.Latitude = latitude;
            station.Longitude = longitude;
            station.Frequencies = frequencies;
            _stations[id] = station;
        }

        // "Shannon, Ireland (7)", or the bare ID for a station not in the table.
        public string Describe(int id)
        {
            Station station;
            if (_stations.TryGetValue(id, out station) && station.Name != null)
            {
                return station.Name + " (" + id + ")";
            }
            return id.ToString(CultureInfo.InvariantCulture);
        }

        // The frequencies whose bits are set in mask, as "8977.0 kHz, 6712.0 kHz", or as indexes when unknown.
        public string DescribeFrequencies(int id, int mask)
        {
            Station station;
            _stations.TryGetValue(id, out station);
            var text = "";
            for (var i = 0; i < 32; i++)
            {
                if (((mask >> i) & 1) == 0)
                {
                    continue;
                }
                if (text.Length > 0)
                {
                    text += ", ";
                }
                if (station != null && i < station.Frequencies.Length)
                {
                    text += station.Frequencies[i].ToString("0.0", CultureInfo.InvariantCulture) + " kHz";
                }
                else
                {
                    text += "#" + i.ToString(CultureInfo.InvariantCulture);
                }
            }
            return text.Length > 0 ? text : "none";
        }

        // Applies a complete system table received over the air when it is newer than the current one (versions are
        // 12-bit and wrap). A station keeps its name when its location moved by less than 1 degree.
        public bool Update(int version, List<Station> stations)
        {
            if (!IsNewer(_version, version))
            {
                return false;
            }
            var old = new Dictionary<int, Station>(_stations);
            _stations.Clear();
            for (var i = 0; i < stations.Count; i++)
            {
                var station = stations[i];
                Station previous;
                if (old.TryGetValue(station.Id, out previous) && Math.Abs(previous.Latitude - station.Latitude) < 1.0 && Math.Abs(previous.Longitude - station.Longitude) < 1.0)
                {
                    station.Name = previous.Name;
                }
                _stations[station.Id] = station;
            }
            _version = version;
            return true;
        }

        private static bool IsNewer(int oldVersion, int newVersion)
        {
            if (newVersion == oldVersion)
            {
                return false;
            }
            return newVersion > oldVersion || newVersion + 4095 - oldVersion < 2048;
        }
    }
}
