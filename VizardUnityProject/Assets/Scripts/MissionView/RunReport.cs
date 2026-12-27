/*
 ISC License

 Copyright (c) 2026, Recep Suluker

 Permission to use, copy, modify, and/or distribute this software for any
 purpose with or without fee is hereby granted, provided that the above
 copyright notice and this permission notice appear in all copies.

 THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
 WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
 MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
 ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
 WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
 ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
 OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Google.Protobuf.WellKnownTypes;

namespace MissionView
{
    /// <summary>What the script reported next to the recording (events.jsonl): its name, the epoch and the burns.</summary>
    public class RunReport
    {
        public string ScriptName;
        public DateTime? Epoch; // UTC at time 0
        public readonly List<BurnEvent> Burns = new List<BurnEvent>();

        public static RunReport Read(string recording)
        {
            RunReport report = new RunReport();
            string path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(recording)) ?? "", "events.jsonl");
            if (!File.Exists(path))
            {
                return report;
            }

            int recordings = 0;
            using (FileStream file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(file))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string head = line.Substring(0, Math.Min(24, line.Length));
                    if (!head.Contains("\"burn\"") && !head.Contains("\"env\"") && !head.Contains("\"started\"") &&
                        !head.Contains("\"vizard\""))
                    {
                        continue; // Most lines are plots and log text
                    }

                    Struct item;
                    try
                    {
                        item = Struct.Parser.ParseJson(line);
                    }
                    catch (Exception error) when (error is Google.Protobuf.InvalidJsonException ||
                                                  error is Google.Protobuf.InvalidProtocolBufferException)
                    {
                        continue;
                    }

                    recordings += report.Add(item) ? 1 : 0;
                }
            }

            // With several recordings in one run it is not known which one a burn belongs to
            if (recordings != 1)
            {
                report.Burns.Clear();
            }

            return report;
        }

        /// <summary>Returns true if the event announces a recording.</summary>
        private bool Add(Struct item)
        {
            switch (Text(item, "t"))
            {
                case "vizard":
                    return true;
                case "started":
                    ScriptName = Text(item, "script");
                    break;
                case "env":
                    if (DateTime.TryParse(Text(item, "epoch_utc"), CultureInfo.InvariantCulture,
                            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime epoch))
                    {
                        Epoch = DateTime.SpecifyKind(epoch, DateTimeKind.Unspecified);
                    }

                    break;
                case "burn":
                    double time = Number(item, "time"), size = Number(item, "dv_mps");
                    if (!double.IsNaN(time) && !double.IsNaN(size))
                    {
                        Burns.Add(new BurnEvent
                        {
                            Name = Text(item, "name") ?? "Burn", Start = time, End = time, DeltaV = size, Reported = true,
                            Direction = Vector(item, "dv_prn_mps"),
                            PropellantKg = Propellant(Number(item, "mass_kg"), size, Number(item, "isp_s"))
                        });
                    }

                    break;
            }

            return false;
        }

        /// <summary>Rocket equation; the mass is the one before the burn. NaN if a value is missing.</summary>
        public static double Propellant(double mass, double deltaV, double impulse)
        {
            return impulse > 0 ? mass * (1 - Math.Exp(-deltaV / (impulse * 9.80665))) : double.NaN;
        }

        private static string Text(Struct item, string key)
        {
            return item.Fields.TryGetValue(key, out Value value) && value.KindCase == Value.KindOneofCase.StringValue
                ? value.StringValue
                : null;
        }

        private static double Number(Struct item, string key)
        {
            return item.Fields.TryGetValue(key, out Value value) && value.KindCase == Value.KindOneofCase.NumberValue
                ? value.NumberValue
                : double.NaN;
        }

        private static Vec3? Vector(Struct item, string key)
        {
            if (!item.Fields.TryGetValue(key, out Value value) || value.KindCase != Value.KindOneofCase.ListValue ||
                value.ListValue.Values.Count != 3)
            {
                return null;
            }

            IList<Value> list = value.ListValue.Values;
            return new Vec3(list[0].NumberValue, list[1].NumberValue, list[2].NumberValue);
        }
    }
}
