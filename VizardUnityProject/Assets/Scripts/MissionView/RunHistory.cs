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
using System.IO;
using VizProtobufferMessage;

namespace MissionView
{
    /// <summary>A celestial body of the recording, in SI units.</summary>
    public class BodyInfo
    {
        public string Name;
        public double Mu;     // [m^3/s^2]
        public double Radius; // [m]
        public bool IsSun => Name.ToLowerInvariant().Contains("sun");
    }

    /// <summary>A burn, either reported by the script or found from a jump in the velocity.</summary>
    public class BurnEvent
    {
        public string Name;
        public double Start;  // [s]
        public double End;    // [s] equal to Start for an impulsive burn
        public double DeltaV; // [m/s]
        public bool Reported; // True if the script reported it
        public Vec3? Direction; // [m/s] Along the velocity, the position and the orbit normal, as apply_burn takes it
        public double PropellantKg = double.NaN;
    }

    public struct TimeSpanEvent
    {
        public double Start; // [s]
        public double End;   // [s]
    }

    /// <summary>A body-fixed position in single precision, to keep long runs small.</summary>
    public struct FixedPoint
    {
        private readonly float x, y, z; // [km]
        public FixedPoint(Vec3 meters) { x = (float) (meters.X / 1e3); y = (float) (meters.Y / 1e3); z = (float) (meters.Z / 1e3); }
        public bool Valid => x != 0 || y != 0 || z != 0;
        public Vec3 Meters => new Vec3(x * 1e3, y * 1e3, z * 1e3);
    }

    /// <summary>Altitude, speed and events of one spacecraft over the whole run.</summary>
    public class SpacecraftTrack
    {
        public string Name;
        public int MessageIndex; // Index in VizMessage.Spacecraft
        public BodyInfo Body;    // Central body, null if the recording has no celestial body
        public int BodyIndex = -1;
        public readonly List<float> AltitudeKm = new List<float>();
        public readonly List<float> SpeedKms = new List<float>();
        public readonly List<FixedPoint> Fixed = new List<FixedPoint>();
        public readonly List<FixedPoint> Path = new List<FixedPoint>(); // From the central body, inertial axes
        public readonly List<float>[] Attitude = Lists(3);   // Modified Rodrigues parameters
        public readonly List<float>[] NadirAngles = Lists(3); // [deg] Between the body axes and straight down
        public readonly List<float>[] SunAngles = Lists(3);   // [deg] Between the body axes and the Sun
        public readonly List<float> RateDegS = new List<float>(); // [deg/s] From one frame to the next
        public List<BurnEvent> Burns = new List<BurnEvent>();
        public List<TimeSpanEvent> Eclipses = new List<TimeSpanEvent>();

        internal readonly List<Vec3> Jump = new List<Vec3>();     // Velocity change that gravity does not explain
        internal readonly Dictionary<int, Vec3> Directions = new Dictionary<int, Vec3>(); // Of the jumps above the limit
        internal readonly List<float> JumpLimit = new List<float>(); // Size a jump must exceed at this frame
        internal readonly List<bool> Shadow = new List<bool>();
        internal double[] LastTurn; // Inertial to body axes in the last frame
        internal Vec3 LastR, LastV;
        internal bool HasLast;

        /// <summary>True if the recording says that the central body hides the Sun in this frame.</summary>
        public bool InShadow(int index)
        {
            return index >= 0 && index < Shadow.Count && Shadow[index];
        }

        private static List<float>[] Lists(int count)
        {
            List<float>[] lists = new List<float>[count];
            for (int i = 0; i < count; i++)
            {
                lists[i] = new List<float>();
            }

            return lists;
        }
    }

    public struct Vec3
    {
        public double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(double s, Vec3 a) => new Vec3(s * a.X, s * a.Y, s * a.Z);
        public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vec3 Cross(Vec3 a, Vec3 b) =>
            new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public double Length => Math.Sqrt(Dot(this, this));

        public static Vec3 From(IList<double> values, Vec3 fallback)
        {
            return values.Count >= 3 ? new Vec3(values[0], values[1], values[2]) : fallback;
        }
    }

    /// <summary>Osculating orbit at one instant.</summary>
    public struct OrbitState
    {
        public double AltitudeKm, SpeedKms, PeriapsisKm, ApoapsisKm, Eccentricity, InclinationDeg, PeriodS;
        public bool Bound; // False on an escape trajectory: no apoapsis and no period
    }

    /// <summary>
    /// History of a run: read once from the recording (or collected from the live stream), independent of
    /// Vizard's message buffer, which holds only a part of a long recording. Does not use Unity, so it can
    /// be read on a worker thread and tested on its own.
    /// </summary>
    public class RunHistory
    {
        public const int MaxSpacecraft = 16;
        private const double SunRadius = 695700e3;      // [m]
        private const double AstronomicalUnit = 1.495978707e11; // [m]
        private const double MinBurn = 0.2;             // [m/s] smaller velocity jumps are not shown as burns

        public readonly List<double> Times = new List<double>(); // [s]
        public readonly List<SpacecraftTrack> Tracks = new List<SpacecraftTrack>();
        public List<GroundStation> Stations = new List<GroundStation>();
        public string ScriptName => report.ScriptName; // Null if unknown
        public DateTime? Epoch => report.Epoch;        // UTC at time 0 stated by the script
        public bool SunKnown { get; private set; }

        private readonly List<BodyInfo> bodies;
        private RunReport report = new RunReport();
        private int sunIndex = -1;
        private Vec3[] bodyR, bodyV;
        private readonly double[][] bodyRotation; // Inertial to body-fixed, by rows
        private readonly bool[] bodyTurns; // True once a body was recorded turned

        public RunHistory(List<BodyInfo> bodies)
        {
            this.bodies = bodies;
            bodyR = new Vec3[bodies.Count];
            bodyV = new Vec3[bodies.Count];
            bodyRotation = new double[bodies.Count][];
            bodyTurns = new bool[bodies.Count];
            sunIndex = bodies.FindIndex(b => b.IsSun);
        }

        public double StartTime => Times.Count > 0 ? Times[0] : 0;
        public double EndTime => Times.Count > 0 ? Times[Times.Count - 1] : 0;

        /// <summary>Reads a whole recording. The frame count matches MessageList.TimestepsTotal.</summary>
        public static RunHistory FromFile(string path, List<BodyInfo> bodies)
        {
            RunHistory history = new RunHistory(bodies);
            history.report = RunReport.Read(path);
            using (FileStream file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (BufferedStream stream = new BufferedStream(file, 1 << 20))
            {
                long length = file.Length;
                while (stream.Position < length)
                {
                    VizMessage message;
                    try
                    {
                        message = VizMessage.Parser.ParseDelimitedFrom(stream);
                    }
                    catch (Google.Protobuf.InvalidProtocolBufferException)
                    {
                        continue; // MessageList skips these frames too
                    }

                    // MessageList ignores empty messages until it has two good ones
                    if (history.Times.Count < 2 && message.CalculateSize() == 0)
                    {
                        continue;
                    }

                    history.Append(message);
                }
            }

            history.FindEvents();
            return history;
        }

        /// <summary>Adds one frame.</summary>
        public void Append(VizMessage message)
        {
            EarthRotation.Apply(message, Epoch);
            double time = message.CurrentTime != null ? message.CurrentTime.SimTimeElapsed / 1e9 : EndTime;
            for (int i = 0; i < bodies.Count && i < message.CelestialBodies.Count; i++)
            {
                bodyR[i] = Vec3.From(message.CelestialBodies[i].Position, bodyR[i]);
                bodyV[i] = Vec3.From(message.CelestialBodies[i].Velocity, bodyV[i]);
                if (message.CelestialBodies[i].Rotation.Count == 9)
                {
                    bodyRotation[i] = bodyRotation[i] ?? new double[9];
                    message.CelestialBodies[i].Rotation.CopyTo(bodyRotation[i], 0);
                    bodyTurns[i] |= !EarthRotation.IsIdentity(bodyRotation[i]);
                }
            }

            if (Times.Count == 0)
            {
                CreateTracks(message);
            }

            double step = Times.Count > 0 ? time - EndTime : 0;
            Times.Add(time);
            foreach (SpacecraftTrack track in Tracks)
            {
                AppendTo(track, message, time, step);
            }
        }

        /// <summary>False if the recording keeps the body fixed, so that longitudes are not those of a real date.</summary>
        public bool Turns(SpacecraftTrack track)
        {
            return track.BodyIndex >= 0 && bodyTurns[track.BodyIndex];
        }

        private void CreateTracks(VizMessage message)
        {
            Stations = GroundStations.For(message, bodies);
            for (int i = 0; i < message.Spacecraft.Count && Tracks.Count < MaxSpacecraft; i++)
            {
                VizMessage.Types.Spacecraft craft = message.Spacecraft[i];
                if (craft.ParentSpacecraftName != "")
                {
                    continue; // A part of another spacecraft
                }

                SpacecraftTrack track = new SpacecraftTrack {Name = craft.SpacecraftName, MessageIndex = i};
                track.BodyIndex = CentralBody(Vec3.From(craft.Position, new Vec3()));
                track.Body = track.BodyIndex >= 0 ? bodies[track.BodyIndex] : null;
                Tracks.Add(track);
                SunKnown |= track.Body != null && !track.Body.IsSun && (sunIndex >= 0 || SunFromEpoch(track.Body));
            }
        }

        /// <summary>The smallest sphere of influence that holds the spacecraft at the start of the run.</summary>
        private int CentralBody(Vec3 position)
        {
            int heaviest = -1;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i].Mu > 0 && (heaviest < 0 || bodies[i].Mu > bodies[heaviest].Mu))
                {
                    heaviest = i;
                }
            }

            int best = heaviest;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (i == heaviest || bodies[i].Mu <= 0 || bodies[i].Mu >= bodies[best].Mu)
                {
                    continue;
                }

                // Distance to the nearest heavier body sets the size of the sphere of influence
                double sphere = 0;
                for (int j = 0; j < bodies.Count; j++)
                {
                    if (bodies[j].Mu > bodies[i].Mu)
                    {
                        double size = (bodyR[j] - bodyR[i]).Length * Math.Pow(bodies[i].Mu / bodies[j].Mu, 0.4);
                        sphere = sphere == 0 ? size : Math.Min(sphere, size);
                    }
                }

                if ((position - bodyR[i]).Length < sphere)
                {
                    best = i;
                }
            }

            return best;
        }

        private void AppendTo(SpacecraftTrack track, VizMessage message, double time, double step)
        {
            Vec3 jump = new Vec3();
            float limit = float.MaxValue;
            float altitude = float.NaN, speed = float.NaN;
            bool shadow = false;
            FixedPoint ground = new FixedPoint(), path = new FixedPoint();
            if (track.Body != null && track.MessageIndex < message.Spacecraft.Count)
            {
                VizMessage.Types.Spacecraft craft = message.Spacecraft[track.MessageIndex];
                Vec3 r = Vec3.From(craft.Position, bodyR[track.BodyIndex]) - bodyR[track.BodyIndex];
                Vec3 v = Vec3.From(craft.Velocity, bodyV[track.BodyIndex]) - bodyV[track.BodyIndex];
                double distance = r.Length;
                if (distance > 0)
                {
                    altitude = (float) ((distance - track.Body.Radius) / 1e3);
                    speed = (float) (v.Length / 1e3);
                    ground = new FixedPoint(Turn(bodyRotation[track.BodyIndex], r));
                    path = new FixedPoint(r);
                    shadow = SunKnown && InUmbra(r, SunFrom(track, r, time), track.Body.Radius);
                    if (track.HasLast && step > 0)
                    {
                        jump = v - Coast(track.LastR, track.LastV, step, track.Body.Mu);
                        // Oblateness and other small forces also change the velocity: stay well above them
                        double lowest = Math.Min(distance, track.LastR.Length);
                        double oblateness = track.Body.Radius > 40e6 ? 0.016 : 0.002;
                        double ratio = track.Body.Radius / lowest;
                        double disturbance = 3 * oblateness * ratio * ratio * track.Body.Mu / (lowest * lowest);
                        limit = (float) Math.Max(MinBurn, 3 * disturbance * step);
                        if (jump.Length > limit)
                        {
                            track.Directions[Times.Count - 1] = AlongOrbit(jump, track.LastR, track.LastV);
                        }
                    }

                    track.LastR = r;
                    track.LastV = v;
                }

                track.HasLast = distance > 0;
            }

            track.AltitudeKm.Add(altitude);
            track.SpeedKms.Add(speed);
            track.Fixed.Add(ground);
            track.Path.Add(path);
            AppendAttitude(track, message, time, step, path);
            track.Jump.Add(jump);
            track.JumpLimit.Add(limit);
            track.Shadow.Add(shadow);
        }

        private void AppendAttitude(SpacecraftTrack track, VizMessage message, double time, double step,
            FixedPoint path)
        {
            double[] turn = null;
            if (track.MessageIndex < message.Spacecraft.Count &&
                message.Spacecraft[track.MessageIndex].Rotation.Count >= 3)
            {
                IList<double> sigma = message.Spacecraft[track.MessageIndex].Rotation;
                turn = FromRodrigues(sigma[0], sigma[1], sigma[2]);
                for (int i = 0; i < 3; i++)
                {
                    track.Attitude[i].Add((float) sigma[i]);
                }
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    track.Attitude[i].Add(float.NaN);
                }
            }

            Vec3 r = path.Meters;
            Vec3 toSun = turn != null && path.Valid && SunKnown ? SunFrom(track, r, time) : new Vec3();
            for (int i = 0; i < 3; i++)
            {
                Vec3 axis = turn != null ? new Vec3(turn[3 * i], turn[3 * i + 1], turn[3 * i + 2]) : new Vec3();
                track.NadirAngles[i].Add(turn != null && path.Valid ? Angle(axis, -1 * r) : float.NaN);
                track.SunAngles[i].Add(toSun.Length > 0 ? Angle(axis, toSun) : float.NaN);
            }

            float rate = float.NaN;
            if (turn != null && track.LastTurn != null && step > 0)
            {
                double trace = 0;
                for (int i = 0; i < 9; i++)
                {
                    trace += turn[i] * track.LastTurn[i];
                }

                rate = (float) (Math.Acos(Math.Max(-1, Math.Min(1, (trace - 1) / 2))) * 180 / Math.PI / step);
            }

            if (track.RateDegS.Count == 1 && !float.IsNaN(rate))
            {
                track.RateDegS[0] = rate; // The first frame has no frame before it
            }

            track.RateDegS.Add(rate);
            track.LastTurn = turn;
        }

        private static float Angle(Vec3 a, Vec3 b)
        {
            double cosine = Vec3.Dot(a, b) / (a.Length * b.Length);
            return (float) (Math.Acos(Math.Max(-1, Math.Min(1, cosine))) * 180 / Math.PI);
        }

        /// <summary>Rotation matrix by rows from modified Rodrigues parameters: inertial to body axes.</summary>
        public static double[] FromRodrigues(double x, double y, double z)
        {
            double square = x * x + y * y + z * z, rest = 1 - square, scale = 1 / ((1 + square) * (1 + square));
            return new[]
            {
                scale * (4 * (2 * x * x - square) + rest * rest), scale * (8 * x * y + 4 * z * rest),
                scale * (8 * x * z - 4 * y * rest),
                scale * (8 * y * x - 4 * z * rest), scale * (4 * (2 * y * y - square) + rest * rest),
                scale * (8 * y * z + 4 * x * rest),
                scale * (8 * z * x + 4 * y * rest), scale * (8 * z * y - 4 * x * rest),
                scale * (4 * (2 * z * z - square) + rest * rest)
            };
        }

        private static Vec3 Turn(double[] matrix, Vec3 r)
        {
            return matrix == null
                ? r
                : new Vec3(matrix[0] * r.X + matrix[1] * r.Y + matrix[2] * r.Z,
                    matrix[3] * r.X + matrix[4] * r.Y + matrix[5] * r.Z,
                    matrix[6] * r.X + matrix[7] * r.Y + matrix[8] * r.Z);
        }

        /// <summary>Splits a velocity change along the velocity, the position and the orbit normal.</summary>
        public static Vec3 AlongOrbit(Vec3 change, Vec3 r, Vec3 v)
        {
            Vec3 forward = 1 / v.Length * v, outward = 1 / r.Length * r, h = Vec3.Cross(r, v);
            double cosine = Vec3.Dot(forward, outward), rest = 1 - cosine * cosine;
            if (h.Length <= 0 || rest < 1e-9)
            {
                return new Vec3(Vec3.Dot(change, forward), 0, 0); // Straight up or down: there is no orbit plane
            }

            // The two directions in the plane are only perpendicular on a circular orbit
            double a = Vec3.Dot(change, forward), b = Vec3.Dot(change, outward);
            return new Vec3((a - cosine * b) / rest, (b - cosine * a) / rest, Vec3.Dot(change, h) / h.Length);
        }

        /// <summary>Velocity after coasting for a time under the gravity of the central body only.</summary>
        private static Vec3 Coast(Vec3 r, Vec3 v, double time, double mu)
        {
            // Steps of at most 10 s and 1/100 of the local orbit time scale
            double scale = Math.Sqrt(Math.Pow(r.Length, 3) / mu);
            int steps = (int) Math.Min(2000, Math.Max(1, Math.Ceiling(time / Math.Min(10, 0.06 * scale))));
            double h = time / steps;
            for (int i = 0; i < steps; i++)
            {
                Vec3 a1 = Gravity(r, mu);
                Vec3 v2 = v + h / 2 * a1, a2 = Gravity(r + h / 2 * v, mu);
                Vec3 v3 = v + h / 2 * a2, a3 = Gravity(r + h / 2 * v2, mu);
                Vec3 v4 = v + h * a3, a4 = Gravity(r + h * v3, mu);
                r += h / 6 * (v + 2 * v2 + 2 * v3 + v4);
                v += h / 6 * (a1 + 2 * a2 + 2 * a3 + a4);
            }

            return v;
        }

        private static Vec3 Gravity(Vec3 r, double mu)
        {
            double distance = r.Length;
            return -mu / (distance * distance * distance) * r;
        }

        private bool SunFromEpoch(BodyInfo body)
        {
            return Epoch.HasValue && body.Name.ToLowerInvariant().Contains("earth");
        }

        private Vec3 SunFrom(SpacecraftTrack track, Vec3 r, double time)
        {
            return sunIndex >= 0
                ? bodyR[sunIndex] - bodyR[track.BodyIndex] - r
                : SunFromEarth(Epoch.Value.AddSeconds(time)) - r;
        }

        /// <summary>Sun position from the Earth, low-precision formula of the Astronomical Almanac (0.01 deg).</summary>
        public static Vec3 SunFromEarth(DateTime utc)
        {
            double days = (utc - new DateTime(2000, 1, 1, 12, 0, 0)).TotalDays;
            double rad = Math.PI / 180;
            double anomaly = (357.528 + 0.9856003 * days) * rad;
            double longitude = (280.460 + 0.9856474 * days + 1.915 * Math.Sin(anomaly) +
                                0.020 * Math.Sin(2 * anomaly)) * rad;
            double obliquity = (23.439 - 0.0000004 * days) * rad;
            double distance = (1.00014 - 0.01671 * Math.Cos(anomaly) - 0.00014 * Math.Cos(2 * anomaly)) *
                              AstronomicalUnit;
            return distance * new Vec3(Math.Cos(longitude), Math.Cos(obliquity) * Math.Sin(longitude),
                Math.Sin(obliquity) * Math.Sin(longitude));
        }

        /// <summary>True if the body hides the whole Sun.</summary>
        public static bool InUmbra(Vec3 r, Vec3 toSun, double radius)
        {
            double distance = r.Length, sunDistance = toSun.Length;
            if (distance <= radius || sunDistance <= SunRadius)
            {
                return false;
            }

            double sunAngle = Math.Asin(SunRadius / sunDistance);
            double bodyAngle = Math.Asin(radius / distance);
            double cosine = -Vec3.Dot(r, toSun) / (distance * sunDistance);
            double separation = Math.Acos(Math.Max(-1, Math.Min(1, cosine)));
            return separation <= bodyAngle - sunAngle;
        }

        /// <summary>Turns the collected frames into burns and eclipses.</summary>
        public void FindEvents()
        {
            foreach (SpacecraftTrack track in Tracks)
            {
                track.Eclipses = FindEclipses(track);
                track.Burns = FindBurns(track);
                // A reported burn has no spacecraft name: it can only be placed in a run with one spacecraft
                if (Tracks.Count == 1 && report.Burns.Count > 0)
                {
                    foreach (BurnEvent burn in report.Burns)
                    {
                        double margin = 1.5 * LongestStepNear(burn.Start);
                        track.Burns.RemoveAll(found => found.Start - margin <= burn.Start &&
                                                       burn.Start <= found.End + margin);
                    }

                    track.Burns.AddRange(report.Burns);
                    track.Burns.Sort((a, b) => a.Start.CompareTo(b.Start));
                }

                int number = 0;
                foreach (BurnEvent burn in track.Burns)
                {
                    number++;
                    if (!burn.Reported)
                    {
                        burn.Name = "Burn " + number;
                    }
                }
            }
        }

        private double LongestStepNear(double time)
        {
            int index = IndexAt(time);
            double longest = 0;
            for (int i = Math.Max(1, index - 1); i <= Math.Min(Times.Count - 1, index + 2); i++)
            {
                longest = Math.Max(longest, Times[i] - Times[i - 1]);
            }

            return longest;
        }

        private List<TimeSpanEvent> FindEclipses(SpacecraftTrack track)
        {
            List<TimeSpanEvent> spans = new List<TimeSpanEvent>();
            for (int i = 0; i < track.Shadow.Count; i++)
            {
                if (track.Shadow[i])
                {
                    int first = i;
                    while (i + 1 < track.Shadow.Count && track.Shadow[i + 1])
                    {
                        i++;
                    }

                    spans.Add(new TimeSpanEvent {Start = Times[first], End = Times[i]});
                }
            }

            return spans;
        }

        private List<BurnEvent> FindBurns(SpacecraftTrack track)
        {
            List<BurnEvent> burns = new List<BurnEvent>();
            int count = track.Jump.Count;
            if (count < 3)
            {
                return burns;
            }

            double[] sizes = new double[count];
            for (int i = 0; i < count; i++)
            {
                sizes[i] = track.Jump[i].Length;
            }

            double[] sorted = (double[]) sizes.Clone();
            Array.Sort(sorted);
            // A force that acts all the time, such as drag or low thrust, is not an event
            double usual = 8 * sorted[count / 2];
            for (int i = 1; i < count; i++)
            {
                if (sizes[i] <= track.JumpLimit[i] || sizes[i] <= usual)
                {
                    continue;
                }

                int first = i;
                Vec3 total = track.Jump[i], direction = track.Directions[i];
                while (i + 1 < count && sizes[i + 1] > track.JumpLimit[i + 1] && sizes[i + 1] > usual)
                {
                    i++;
                    total += track.Jump[i];
                    direction += track.Directions[i];
                }

                burns.Add(new BurnEvent
                {
                    Start = Times[first - 1], End = first == i ? Times[first - 1] : Times[i], DeltaV = total.Length,
                    Direction = direction
                });
            }

            return burns;
        }

        /// <summary>Last frame at or before a time.</summary>
        public int IndexAt(double time)
        {
            int index = Times.BinarySearch(time);
            return index >= 0 ? index : Math.Max(0, ~index - 1);
        }

        /// <summary>Frame closest to a time.</summary>
        public int NearestIndex(double time)
        {
            int index = IndexAt(time);
            return index + 1 < Times.Count && Times[index + 1] - time < time - Times[index] ? index + 1 : index;
        }

        /// <summary>Osculating orbit of a spacecraft in a message.</summary>
        public static OrbitState? StateIn(VizMessage message, SpacecraftTrack track)
        {
            if (track?.Body == null || track.MessageIndex >= message.Spacecraft.Count ||
                track.BodyIndex >= message.CelestialBodies.Count)
            {
                return null;
            }

            Vec3 zero = new Vec3();
            VizMessage.Types.Spacecraft craft = message.Spacecraft[track.MessageIndex];
            VizMessage.Types.CelestialBody body = message.CelestialBodies[track.BodyIndex];
            Vec3 r = Vec3.From(craft.Position, zero) - Vec3.From(body.Position, zero);
            Vec3 v = Vec3.From(craft.Velocity, zero) - Vec3.From(body.Velocity, zero);
            double mu = track.Body.Mu, distance = r.Length, speed = v.Length;
            if (distance <= 0 || mu <= 0)
            {
                return null;
            }

            Vec3 h = Vec3.Cross(r, v);
            Vec3 e = 1 / mu * Vec3.Cross(v, h) - 1 / distance * r;
            double eccentricity = e.Length;
            double energy = speed * speed / 2 - mu / distance;
            double momentum = h.Length;
            OrbitState state = new OrbitState
            {
                AltitudeKm = (distance - track.Body.Radius) / 1e3,
                SpeedKms = speed / 1e3,
                Eccentricity = eccentricity,
                PeriapsisKm = (momentum * momentum / mu / (1 + eccentricity) - track.Body.Radius) / 1e3,
                InclinationDeg = momentum > 0 ? Math.Acos(Math.Max(-1, Math.Min(1, h.Z / momentum))) * 180 / Math.PI : 0,
                Bound = energy < 0
            };
            if (state.Bound)
            {
                double a = -mu / (2 * energy);
                state.ApoapsisKm = (a * (1 + eccentricity) - track.Body.Radius) / 1e3;
                state.PeriodS = 2 * Math.PI * Math.Sqrt(a * a * a / mu);
            }

            return state;
        }
    }
}
