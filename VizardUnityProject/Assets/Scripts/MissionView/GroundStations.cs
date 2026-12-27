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
using VizProtobufferMessage;

namespace MissionView
{
    public class GroundStation
    {
        public string Name;
        public int BodyIndex;
        public Vec3 Position; // [m] body-fixed
        public Vec3 Up;       // Unit vector, body-fixed
        public double Latitude, Longitude; // [deg]
        public double? OwnMask; // [deg] Lowest elevation that the recording gives for this station
        public bool On = true;
    }

    public class PassEvent
    {
        public GroundStation Station;
        public double Start, End; // [s]
        public double MaxElevation; // [deg]
        public bool OpenStart, OpenEnd; // True if the run starts or ends during the pass
    }

    /// <summary>Stations, latitudes and passes. Earth is the WGS 84 ellipsoid, other bodies are spheres.</summary>
    public static class GroundStations
    {
        private const double EarthRadius = 6378137, EarthFlattening = 1 / 298.257223563;
        private const double Degree = Math.PI / 180;

        private static readonly (string name, double latitude, double longitude)[] Defaults =
        {
            ("Ankara", 39.93, 32.86), ("Alexandria, VA", 38.81, -77.05), ("Würzburg", 49.79, 9.95),
            ("Quito", -0.18, -78.47), ("Tokyo", 35.69, 139.69)
        };

        /// <summary>The stations of the recording, or a few well-known places on the Earth if it has none.</summary>
        public static List<GroundStation> For(VizMessage message, List<BodyInfo> bodies)
        {
            List<GroundStation> stations = new List<GroundStation>();
            foreach (VizMessage.Types.Location location in message.Locations)
            {
                int body = bodies.FindIndex(item => item.Name == location.ParentBodyName);
                if (body < 0 || location.RGPP.Count < 3 || location.IsHidden)
                {
                    continue;
                }

                Vec3 position = Vec3.From(location.RGPP, new Vec3());
                if (position.Length <= 0)
                {
                    continue;
                }

                GroundStation station = new GroundStation
                {
                    Name = location.StationName, BodyIndex = body, Position = position,
                    Up = Vec3.From(location.GHatP, new Vec3()),
                    OwnMask = location.FieldOfView > 0 && location.FieldOfView < 180
                        ? 90 - location.FieldOfView / 2
                        : (double?) null
                };
                LatitudeLongitude(position, bodies[body], out station.Latitude, out station.Longitude);
                station.Up = station.Up.Length > 0
                    ? 1 / station.Up.Length * station.Up
                    : Direction(station.Latitude, station.Longitude);
                stations.Add(station);
            }

            int earth = bodies.FindIndex(item => EarthRotation.IsEarth(item.Name));
            if (stations.Count == 0 && earth >= 0)
            {
                foreach ((string name, double latitude, double longitude) in Defaults)
                {
                    stations.Add(new GroundStation
                    {
                        Name = name, BodyIndex = earth, Latitude = latitude, Longitude = longitude,
                        Up = Direction(latitude, longitude), Position = EarthSurface(latitude, longitude)
                    });
                }
            }

            return stations;
        }

        public static Vec3 Direction(double latitude, double longitude)
        {
            double flat = Math.Cos(latitude * Degree);
            return new Vec3(flat * Math.Cos(longitude * Degree), flat * Math.Sin(longitude * Degree),
                Math.Sin(latitude * Degree));
        }

        private static Vec3 EarthSurface(double latitude, double longitude)
        {
            double squared = EarthFlattening * (2 - EarthFlattening);
            Vec3 up = Direction(latitude, longitude);
            double normal = EarthRadius / Math.Sqrt(1 - squared * up.Z * up.Z);
            return new Vec3(normal * up.X, normal * up.Y, normal * (1 - squared) * up.Z);
        }

        /// <summary>Latitude and longitude [deg] below a body-fixed position.</summary>
        public static void LatitudeLongitude(Vec3 position, BodyInfo body, out double latitude, out double longitude)
        {
            double flat = Math.Sqrt(position.X * position.X + position.Y * position.Y);
            longitude = Math.Atan2(position.Y, position.X) / Degree;
            if (!EarthRotation.IsEarth(body.Name))
            {
                latitude = Math.Atan2(position.Z, flat) / Degree;
                return;
            }

            // Bowring's formula, far better than 1e-6 deg at these heights
            double b = EarthRadius * (1 - EarthFlattening);
            double first = EarthFlattening * (2 - EarthFlattening), second = first / (1 - first);
            double angle = Math.Atan2(position.Z * EarthRadius, flat * b);
            latitude = Math.Atan2(position.Z + second * b * Math.Pow(Math.Sin(angle), 3),
                flat - first * EarthRadius * Math.Pow(Math.Cos(angle), 3)) / Degree;
        }

        /// <summary>Elevation [deg] of a body-fixed position [m] above the horizon of a station.</summary>
        public static double Elevation(GroundStation station, Vec3 position)
        {
            Vec3 line = position - station.Position;
            double range = line.Length;
            return range > 0 ? Math.Asin(Math.Max(-1, Math.Min(1, Vec3.Dot(line, station.Up) / range))) / Degree : 90;
        }

        /// <summary>
        /// Angle [deg] at the center of the body between a station and the edge of its view for a spacecraft at a
        /// distance [m] from the center.
        /// </summary>
        public static double CoverageAngle(double stationRadius, double distance, double mask)
        {
            double cosine = stationRadius / distance * Math.Cos(mask * Degree);
            return cosine < 1 ? Math.Acos(cosine) / Degree - mask : 0;
        }

        public static List<PassEvent> Passes(RunHistory history, SpacecraftTrack track, double mask)
        {
            List<PassEvent> passes = new List<PassEvent>();
            foreach (GroundStation station in history.Stations)
            {
                if (!station.On || station.BodyIndex != track.BodyIndex)
                {
                    continue;
                }

                double limit = station.OwnMask ?? mask, last = double.NaN;
                PassEvent pass = null;
                for (int i = 0; i < track.Fixed.Count; i++)
                {
                    double elevation = track.Fixed[i].Valid
                        ? Elevation(station, track.Fixed[i].Meters)
                        : double.NaN;
                    if (elevation >= limit)
                    {
                        if (pass == null)
                        {
                            pass = new PassEvent
                            {
                                Station = station, OpenStart = double.IsNaN(last), MaxElevation = elevation,
                                Start = Crossing(history, i, last, elevation, limit)
                            };
                            passes.Add(pass);
                        }

                        pass.End = history.Times[i];
                        pass.OpenEnd = i == track.Fixed.Count - 1;
                        pass.MaxElevation = Math.Max(pass.MaxElevation, elevation);
                    }
                    else if (pass != null)
                    {
                        if (!double.IsNaN(elevation))
                        {
                            pass.End = Crossing(history, i, last, elevation, limit);
                        }

                        pass = null;
                    }

                    last = elevation;
                }
            }

            passes.Sort((a, b) => a.Start.CompareTo(b.Start));
            return passes;
        }

        /// <summary>Time between frame i - 1 and i at which the elevation reached the limit.</summary>
        private static double Crossing(RunHistory history, int i, double before, double after, double limit)
        {
            if (double.IsNaN(before) || before == after)
            {
                return history.Times[i];
            }

            double step = history.Times[i] - history.Times[i - 1];
            return history.Times[i - 1] + step * (limit - before) / (after - before);
        }
    }
}
