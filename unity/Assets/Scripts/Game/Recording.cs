// A recorded match (#133): one JSON object per line, made by server/scripts/record-match.ts.
//   {"at": ms since the start, "in": <a server message>}    what the phone received
//   {"at": ms since the start, "out": <a phone message>}    what the phone sent
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Game.Client
{
    public sealed class RecordedLine
    {
        public long At;
        public JObject In;                          // null for a line the phone sent
        public JObject Out;                         // null for a line the phone received
    }

    public static class Recording
    {
        public static List<RecordedLine> Read(string text)
        {
            var lines = new List<RecordedLine>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var json = JObject.Parse(line);
                lines.Add(new RecordedLine { At = (long)json["at"], In = json["in"] as JObject, Out = json["out"] as JObject });
            }
            return lines;
        }
    }
}
