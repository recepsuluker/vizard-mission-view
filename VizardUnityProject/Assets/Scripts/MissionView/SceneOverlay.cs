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
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VizProtobufferMessage;

namespace MissionView
{
    /// <summary>
    /// Lines and names over the 3-D scene: flown path, ground track, stations with their cones, burns, the velocity and
    /// the eclipses. Works in true meters and draws on the screen, because Vizard moves and scales distant bodies.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class SceneOverlay : MaskableGraphic
    {
        private struct Line
        {
            public Vector2 From, To;
            public Color32 Color;
            public float Width;
        }

        public bool Path = true, GroundTrack = true, Eclipses = true, Velocity = true, Cones, Stations = true;

        private const int MostVertices = 64000; // Limit of a user interface mesh
        private readonly List<Line> lines = new List<Line>();
        private readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        private int usedLabels;
        private RunHistory history;
        private SpacecraftTrack track;
        private List<PassEvent> passes;
        private double mask;

        // The camera of this frame
        private Transform eyeTransform;
        private Vec3 eye; // [m] From the central body, inertial axes
        private double radius; // [m]
        private float halfHeight, halfWidth;
        private Vector2 size;

        public void Show(RunHistory newHistory, SpacecraftTrack newTrack, List<PassEvent> newPasses, double newMask)
        {
            history = newHistory;
            track = newTrack;
            passes = newPasses;
            mask = newMask;
        }

        public void Hide()
        {
            if (lines.Count > 0 || usedLabels > 0)
            {
                lines.Clear();
                usedLabels = 0;
                HideLabels();
                SetVerticesDirty();
            }
        }

        private void HideLabels()
        {
            for (int i = usedLabels; i < labels.Count; i++)
            {
                labels[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Draws the frame that Vizard shows now.</summary>
        public void Draw(int index)
        {
            VizMessage message = MessageList.CurrentMessage;
            if (track?.Body == null || !CelestialBodyStateUtilities.ViewIsLocal || index >= track.Path.Count ||
                !track.Path[index].Valid || track.MessageIndex >= message.Spacecraft.Count ||
                track.BodyIndex >= message.CelestialBodies.Count || !SetEye(message))
            {
                Hide();
                return;
            }

            lines.Clear();
            usedLabels = 0;
            Vec3 zero = new Vec3();
            VizMessage.Types.CelestialBody body = message.CelestialBodies[track.BodyIndex];
            Vec3 center = Vec3.From(body.Position, zero);
            Vec3 craft = Vec3.From(message.Spacecraft[track.MessageIndex].Position, zero) - center;
            Vec3 speed = Vec3.From(message.Spacecraft[track.MessageIndex].Velocity, zero) -
                         Vec3.From(body.Velocity, zero);
            double[] turn = null;
            if (body.Rotation.Count == 9)
            {
                turn = new double[9];
                body.Rotation.CopyTo(turn, 0);
            }

            bool near = CelestialBodyStateUtilities.ViewIsSpacecraftLocal;
            if (GroundTrack)
            {
                DrawGroundTrack(index, craft.Length, turn);
            }

            if (Path && !near) // Next to the spacecraft it would cross the model; Vizard's orbit line does not
            {
                DrawPath(index);
            }

            if (Stations)
            {
                DrawStations(craft, turn);
            }

            if (!near)
            {
                DrawBurns(index);
            }

            if (Velocity && speed.Length > 0)
            {
                DrawVelocity(craft, speed, near);
            }

            if (!near && Place(craft, out Vector2 at) && !Hidden(craft))
            {
                Write(at + new Vector2(0, 20), track.Name, MissionTheme.Text, TextAlignmentOptions.Bottom, 13);
            }

            HideLabels();
            SetVerticesDirty();
        }

        private bool SetEye(VizMessage message)
        {
            Camera camera = MainCameraUtilities.MainCamera;
            eyeTransform = camera.transform;
            double[] place;
            if (CelestialBodyStateUtilities.ViewIsSpacecraftLocal)
            {
                place = MainCameraUtilities.GetAbsoluteMainCameraPositionInMeters();
            }
            else
            {
                Vector3 position = eyeTransform.position;
                double scale = CelestialBodyStateUtilities.LocalPlanetViewScale;
                place = new[] {position.x * scale, position.y * scale, position.z * scale};
            }

            Vec3 zero = new Vec3();
            double[] target = MainCameraUtilities.GetCameraTargetAbsolutePositionBSK();
            // Unity's x, y, z are the inertial y, z, -x
            eye = new Vec3(-place[2] + target[0], place[0] + target[1], place[1] + target[2]) -
                  Vec3.From(message.CelestialBodies[track.BodyIndex].Position, zero);
            radius = track.Body.Radius;
            halfHeight = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2);
            halfWidth = halfHeight * camera.aspect;
            size = rectTransform.rect.size;
            return size.x > 0;
        }

        /// <summary>Where a point (from the central body, inertial axes) is on the screen. False behind the camera.</summary>
        private bool Place(Vec3 point, out Vector2 place)
        {
            Vec3 ray = point - eye;
            Vector3 local = eyeTransform.InverseTransformDirection(SunLight.ToUnity(ray));
            if (local.z < 0.02f)
            {
                place = Vector2.zero;
                return false;
            }

            place = new Vector2(local.x / (local.z * halfWidth) * size.x / 2, local.y / (local.z * halfHeight) * size.y / 2);
            return Mathf.Abs(place.x) < size.x * 4 && Mathf.Abs(place.y) < size.y * 4;
        }

        /// <summary>True if the planet is in front of the point.</summary>
        private bool Hidden(Vec3 point)
        {
            Vec3 ray = point - eye;
            double a = Vec3.Dot(ray, ray), b = Vec3.Dot(eye, ray), limit = radius * 0.9995;
            double rest = b * b - a * (Vec3.Dot(eye, eye) - limit * limit);
            if (rest <= 0)
            {
                return false;
            }

            double part = (-b - Math.Sqrt(rest)) / a;
            return part > 0 && part < 0.9995;
        }

        private static Vec3 Back(double[] turn, Vec3 p)
        {
            return turn == null
                ? p
                : new Vec3(turn[0] * p.X + turn[3] * p.Y + turn[6] * p.Z, turn[1] * p.X + turn[4] * p.Y + turn[7] * p.Z,
                    turn[2] * p.X + turn[5] * p.Y + turn[8] * p.Z);
        }

        private void Add(Vector2 from, Vector2 to, Color color, float width)
        {
            lines.Add(new Line {From = from, To = to, Color = color, Width = width});
        }

        /// <summary>A curve through points; the part behind the planet is dashed and faint.</summary>
        private void Curve(int first, int last, int most, Func<int, Vec3> pointAt, Color line, float width, bool dotted,
            bool hiddenToo)
        {
            int step = Math.Max(1, (last - first) / most);
            bool hasLast = false;
            Vector2 before = Vector2.zero;
            float run = 0;
            for (int i = first;; i += step)
            {
                i = Math.Min(i, last);
                Vec3 point = pointAt(i);
                bool seen = Place(point, out Vector2 place);
                bool hidden = Hidden(point);
                if (seen && hasLast && (hiddenToo || !hidden))
                {
                    bool shaded = Eclipses && track.InShadow(i);
                    if (shaded && !hidden && !dotted)
                    {
                        Add(before, place, MissionTheme.Fade(MissionTheme.Eclipse, 0.5f), width + 5);
                    }

                    Color color = hidden ? MissionTheme.Fade(line, 0.32f) :
                        shaded && dotted ? MissionTheme.Eclipse : line;
                    if (dotted || hidden)
                    {
                        run = Dash(before, place, color, dotted ? width : width * 0.7f, dotted ? 2.4f : 5, dotted ? 4.2f : 5, run);
                    }
                    else
                    {
                        Add(before, place, color, width);
                    }
                }

                hasLast = seen;
                before = place;
                if (i >= last)
                {
                    break;
                }
            }
        }

        private float Dash(Vector2 from, Vector2 to, Color color, float width, float dash, float gap, float run)
        {
            float length = (to - from).magnitude, cycle = dash + gap;
            if (length > 3000 || length <= 0)
            {
                return run;
            }

            Vector2 along = (to - from) / length;
            for (float at = -run; at < length; at += cycle)
            {
                float start = Mathf.Max(at, 0), end = Mathf.Min(at + dash, length);
                if (end > start)
                {
                    Add(from + along * start, from + along * end, color, width);
                }
            }

            return (run + length) % cycle;
        }

        private void DrawPath(int index)
        {
            if (index > 0)
            {
                Curve(0, index, 900, i => track.Path[i].Meters, MissionTheme.Burn, 2.2f, false, true);
            }
        }

        private void DrawGroundTrack(int index, double distance, double[] turn)
        {
            double half = Math.PI * Math.Sqrt(distance * distance * distance / track.Body.Mu);
            int first = history.IndexAt(history.Times[index] - half), last = history.IndexAt(history.Times[index] + half);
            if (last > first)
            {
                Curve(first, last, 420, i =>
                {
                    Vec3 point = track.Fixed[i].Meters;
                    return Back(turn, radius * 1.002 / point.Length * point);
                }, MissionTheme.Fade(MissionTheme.Text, 0.85f), 1.9f, true, false);
            }
        }

        private void DrawStations(Vec3 craft, double[] turn)
        {
            // On a small planet the names would cover each other
            bool names = radius / eye.Length / halfHeight * size.y / 2 > 80;
            foreach (GroundStation station in history.Stations)
            {
                if (!station.On || station.BodyIndex != track.BodyIndex)
                {
                    continue;
                }

                Vec3 point = Back(turn, 1.002 * station.Position);
                Vec3 up = Back(turn, station.Up), ray = craft - point;
                double limit = station.OwnMask ?? mask;
                bool inView = Math.Asin(Math.Max(-1, Math.Min(1, Vec3.Dot(ray, up) / ray.Length))) * 180 / Math.PI >= limit;
                Color color = inView ? MissionTheme.Pass : Color.Lerp(MissionTheme.Solid, MissionTheme.Pass, 0.7f);
                if (Cones)
                {
                    DrawCone(station, point, craft.Length, limit, turn, inView);
                }

                if (inView && Place(point, out Vector2 from) && Place(craft, out Vector2 to))
                {
                    Add(from, to, MissionTheme.Fade(MissionTheme.Pass, 0.8f), 1.6f); // The link
                }

                if (!Hidden(point) && Place(point, out Vector2 at))
                {
                    Dot(at, color, names ? 7 : 4);
                    if (names)
                    {
                        Write(at + new Vector2(8, 0), station.Name, MissionTheme.Text, TextAlignmentOptions.MidlineLeft, 12);
                    }
                }
            }
        }

        private void DrawCone(GroundStation station, Vec3 point, double distance, double limit, double[] turn, bool inView)
        {
            double angle = GroundStations.CoverageAngle(station.Position.Length, distance, limit) * Math.PI / 180;
            if (!(angle > 0))
            {
                return;
            }

            Vec3 axis = GroundStations.Direction(station.Latitude, station.Longitude);
            Vec3 side = Vec3.Cross(Math.Abs(axis.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0), axis);
            side = 1 / side.Length * side;
            Vec3 other = Vec3.Cross(axis, side);
            Color color = MissionTheme.Fade(MissionTheme.Pass, inView ? 0.8f : 0.35f);
            bool hasLast = false;
            Vector2 before = Vector2.zero, foot = Vector2.zero;
            bool footSeen = !Hidden(point) && Place(point, out foot);
            for (int i = 0; i <= 72; i++)
            {
                double around = i * Math.PI / 36;
                Vec3 edge = Back(turn, distance * (Math.Cos(angle) * axis +
                                                   Math.Sin(angle) * (Math.Cos(around) * side + Math.Sin(around) * other)));
                bool seen = Place(edge, out Vector2 place) && !Hidden(edge);
                if (seen && hasLast)
                {
                    Add(before, place, color, 1.6f);
                }

                if (seen && footSeen && i % 9 == 0 && i < 72)
                {
                    Add(foot, place, MissionTheme.Fade(color, color.a * 0.55f), 1.2f);
                }

                hasLast = seen;
                before = place;
            }
        }

        private void DrawBurns(int index)
        {
            double now = history.Times[index];
            foreach (BurnEvent burn in track.Burns)
            {
                FixedPoint point = track.Path[history.IndexAt(burn.Start)];
                if (!point.Valid || !Place(point.Meters, out Vector2 at))
                {
                    continue;
                }

                bool hidden = Hidden(point.Meters);
                Color color = MissionTheme.Fade(MissionTheme.Burn, hidden ? 0.4f : 1);
                Diamond(at, color, 6, burn.Start <= now);
                // The name shows shortly after the burn, so that names do not cover the scene all the time
                if (!hidden && now >= burn.Start && now - burn.Start < 0.06 * (history.EndTime - history.StartTime))
                {
                    Write(at + new Vector2(0, -12), $"{burn.Name} · {MissionTheme.Number(burn.DeltaV, burn.DeltaV >= 1 ? "0.0" : "0.00")} m/s",
                        MissionTheme.Burn, TextAlignmentOptions.Top, 12);
                }
            }
        }

        private void DrawVelocity(Vec3 craft, Vec3 speed, bool near)
        {
            double length = 0.11 * (craft - eye).Length * (near ? 1.6 : 1);
            Vec3 way = 1 / speed.Length * speed;
            // Next to the spacecraft the arrow starts outside of the model
            double start = near ? 1.1 * SpacecraftStateUtilities.GetMeshDimension(track.MessageIndex) : 0;
            if (Hidden(craft) || !Place(craft + start * way, out Vector2 from) ||
                !Place(craft + (start + length) * way, out Vector2 to))
            {
                return;
            }

            Vector2 along = to - from;
            if (along.magnitude < 8)
            {
                return; // The camera looks along it
            }

            along.Normalize();
            Vector2 side = new Vector2(-along.y, along.x);
            Add(from, to, MissionTheme.Speed, 2.4f);
            Add(to, to - along * 9 + side * 5, MissionTheme.Speed, 2.4f);
            Add(to, to - along * 9 - side * 5, MissionTheme.Speed, 2.4f);
        }

        private void Dot(Vector2 at, Color color, float width)
        {
            // A few crossed bars make a round dot
            for (int i = 0; i < 4; i++)
            {
                Vector2 way = new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4));
                Add(at - way * (width / 2 + 1.5f), at + way * (width / 2 + 1.5f), MissionTheme.Solid, (width + 3) * 0.414f);
            }

            for (int i = 0; i < 4; i++)
            {
                Vector2 way = new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4));
                Add(at - way * (width / 2), at + way * (width / 2), MissionTheme.Fade(color, 1), width * 0.414f);
            }
        }

        private void Diamond(Vector2 at, Color color, float half, bool filled)
        {
            Vector2 up = new Vector2(0, half), right = new Vector2(half, 0);
            if (filled)
            {
                Add(at - (up + right) / 2, at + (up + right) / 2, color, half * 1.41f); // A square on its corner
                return;
            }

            Add(at + up, at + right, color, 1.8f);
            Add(at + right, at - up, color, 1.8f);
            Add(at - up, at - right, color, 1.8f);
            Add(at - right, at + up, color, 1.8f);
        }

        private void Write(Vector2 at, string text, Color color, TextAlignmentOptions alignment, float height)
        {
            if (usedLabels == labels.Count)
            {
                RectTransform rect = MissionTheme.Box("Name", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(200, 20));
                TextMeshProUGUI made = MissionTheme.Label(rect, "", 12, color);
                made.overflowMode = TextOverflowModes.Overflow;
                made.fontMaterial = MissionTheme.OutlinedText;
                labels.Add(made);
            }

            TextMeshProUGUI label = labels[usedLabels++];
            label.gameObject.SetActive(true);
            label.rectTransform.pivot = new Vector2(alignment == TextAlignmentOptions.MidlineLeft ? 0 : 0.5f,
                alignment == TextAlignmentOptions.Top ? 1 : alignment == TextAlignmentOptions.Bottom ? 0 : 0.5f);
            label.rectTransform.anchoredPosition = at;
            label.alignment = alignment;
            label.color = color;
            label.fontSize = height;
            if (label.text != text)
            {
                label.text = text;
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (Line line in lines)
            {
                Vector2 along = line.To - line.From;
                if (along.sqrMagnitude < 1e-6f || mesh.currentVertCount > MostVertices)
                {
                    continue;
                }

                along = along.normalized * (line.Width / 2);
                Vector2 side = new Vector2(-along.y, along.x);
                int first = mesh.currentVertCount;
                mesh.AddVert(line.From + side, line.Color, Vector2.zero);
                mesh.AddVert(line.To + side, line.Color, Vector2.zero);
                mesh.AddVert(line.To - side, line.Color, Vector2.zero);
                mesh.AddVert(line.From - side, line.Color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
        }
    }
}
