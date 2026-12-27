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
    /// <summary>
    /// Turns the Earth in recordings that keep it fixed. A simulation without SPICE records no rotation, but its
    /// script may state the date (the "env" event). The angle is then Greenwich mean sidereal time, so the globe,
    /// Vizard's ground tracks and the ground map agree. Precession is left out: 0.3 deg in longitude in 2026.
    /// </summary>
    public static class EarthRotation
    {
        private static DateTime? epoch;

        /// <summary>Called when Vizard opens a recording.</summary>
        public static void Open(string recording)
        {
            epoch = null;
            try
            {
                epoch = RunReport.Read(recording).Epoch;
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogWarning("Mission View could not read the events of this run: " + error.Message);
            }
        }

        /// <summary>Called for every message that Vizard reads from a recording.</summary>
        public static void Apply(VizMessage message)
        {
            Apply(message, epoch);
        }

        public static void Apply(VizMessage message, DateTime? start)
        {
            if (!start.HasValue || message.CurrentTime == null)
            {
                return;
            }

            foreach (VizMessage.Types.CelestialBody body in message.CelestialBodies)
            {
                if (IsEarth(body.BodyName) && IsIdentity(body.Rotation))
                {
                    double angle = SiderealAngle(start.Value.AddSeconds(message.CurrentTime.SimTimeElapsed / 1e9));
                    double cosine = Math.Cos(angle), sine = Math.Sin(angle);
                    body.Rotation[0] = cosine;
                    body.Rotation[1] = sine;
                    body.Rotation[3] = -sine;
                    body.Rotation[4] = cosine;
                }
            }
        }

        public static bool IsEarth(string name)
        {
            return name.ToLowerInvariant().Contains("earth");
        }

        public static bool IsIdentity(IList<double> matrix)
        {
            if (matrix.Count != 9)
            {
                return false;
            }

            for (int i = 0; i < 9; i++)
            {
                if (matrix[i] != (i % 4 == 0 ? 1 : 0))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Greenwich mean sidereal time [rad].</summary>
        public static double SiderealAngle(DateTime utc)
        {
            double days = (utc - new DateTime(2000, 1, 1, 12, 0, 0)).TotalDays;
            return (280.46061837 + 360.98564736629 * days) % 360 * Math.PI / 180;
        }
    }
}
