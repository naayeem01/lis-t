using System;
using System.Collections.Generic;

namespace LisCommon.Models
{
    public class TestResult
    {
        public long Id { get; set; }
        public string SampleId { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public Dictionary<string, string> Parameters { get; set; } = new();
        public string RawMessage { get; set; } = string.Empty;
    }
}
