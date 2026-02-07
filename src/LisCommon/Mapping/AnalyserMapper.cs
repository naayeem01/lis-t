using System.Collections.Generic;

namespace LisCommon.Mapping
{
    public static class AnalyserMapper
    {
        // Maps analyser parameter codes/labels to LIS parameter names
        public static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
        {
            { "GLU", "GLU" },
            { "PRO", "PRO" },
            { "LEU", "LEU" },
            { "BLD", "BLD" },
            { "NIT", "NIT" },
            { "KET", "KET" },
            { "PH",  "PH"  },
            { "SG",  "SG"  },
        };

        public static string? ToLis(string key)
        {
            if (Map.TryGetValue(key, out var v)) return v;
            return null;
        }
    }
}
