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

namespace MissionView
{
    /// <summary>Flat map with the ground track, the stations, the burns and the spacecraft. Large or as an inset.</summary>
    public class TrackMap
    {
        public static bool ShowEclipses = true;

        private readonly RectTransform map, craftDot, stationLayer, burnLayer;
        private readonly RawImage picture;
        private readonly MapGraphic wholeTrack, shade, nearTrack, coverage;
        private readonly TextMeshProUGUI craftText;
        private readonly bool small;
        private readonly List<KeyValuePair<GroundStation, Image>> dots = new List<KeyValuePair<GroundStation, Image>>();
        private static Material flatMap;

        private RunHistory history;
        private SpacecraftTrack track;
        private double mask;
        private int drawnIndex = -1;

        public TrackMap(RectTransform area, bool small)
        {
            map = area;
            this.small = small;
            map.gameObject.AddComponent<RectMask2D>();
            picture = MissionTheme.Fill("Surface", map).gameObject.AddComponent<RawImage>();
            picture.color = MissionTheme.Line;
            picture.raycastTarget = false;
            MapGraphic grid = Lines("Grid");
            Color gridColor = MissionTheme.Fade(MissionTheme.Text, 0.12f);
            for (int longitude = -150; longitude < 180; longitude += 30)
            {
                grid.Add(new List<Vector2> {new Vector2(longitude, -90), new Vector2(longitude, 90)}, gridColor, 1.2f);
            }

            for (int latitude = -60; latitude < 90; latitude += 30)
            {
                Color color = latitude == 0 ? MissionTheme.Fade(MissionTheme.Text, 0.26f) : gridColor;
                grid.Add(new List<Vector2> {new Vector2(-180, latitude), new Vector2(0, latitude), new Vector2(180, latitude)},
                    color, 1.2f);
            }

            coverage = Lines("Coverage");
            wholeTrack = Lines("Whole track");
            shade = Lines("Eclipses");
            nearTrack = Lines("Track of this orbit");
            stationLayer = MissionTheme.Fill("Stations", map);
            burnLayer = MissionTheme.Fill("Burns", map);
            craftDot = Dot(map, MissionTheme.Text, small ? 7 : 10, MissionTheme.Burn);
            craftText = MissionTheme.Label(Beside(craftDot), "", 12, MissionTheme.Text);
        }

        private MapGraphic Lines(string name)
        {
            MapGraphic lines = MissionTheme.Fill(name, map).gameObject.AddComponent<MapGraphic>();
            lines.raycastTarget = false;
            return lines;
        }

        private static RectTransform Dot(Transform parent, Color color, float size, Color edgeColor)
        {
            RectTransform edge = MissionTheme.Box("Dot", parent, Vector2.zero, Vector2.zero,
                new Vector2(-size / 2 - 2, -size / 2 - 2), new Vector2(size / 2 + 2, size / 2 + 2));
            MissionTheme.Round(edge, edgeColor);
            MissionTheme.Round(MissionTheme.Box("Fill", edge, Vector2.zero, Vector2.one, new Vector2(2, 2),
                new Vector2(-2, -2)), color);
            return edge;
        }

        private static RectTransform Beside(RectTransform dot)
        {
            return MissionTheme.Box("Name", dot, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(5, -9),
                new Vector2(165, 9));
        }

        public void Redraw()
        {
            drawnIndex = -1;
        }

        public void Show(RunHistory newHistory, SpacecraftTrack newTrack, double newMask, Texture surface)
        {
            history = newHistory;
            track = newTrack;
            mask = newMask;
            drawnIndex = -1;
            ShowSurface(surface);
            craftText.text = small ? "" : track.Name;
            craftDot.gameObject.SetActive(track.Body != null);
            wholeTrack.Clear();
            shade.Clear();
            if (track.Body != null)
            {
                wholeTrack.Add(Points(0, track.Fixed.Count - 1, 6000), MissionTheme.Fade(MissionTheme.Altitude, 0.4f),
                    small ? 1.2f : 1.5f);
                if (ShowEclipses)
                {
                    foreach (TimeSpanEvent span in track.Eclipses)
                    {
                        shade.Add(Points(history.IndexAt(span.Start), history.IndexAt(span.End), 400),
                            MissionTheme.Fade(MissionTheme.Eclipse, 0.26f), small ? 5 : 9);
                    }
                }
            }

            ShowStations();
            ShowBurns();
        }

        private void ShowSurface(Texture surface)
        {
            Texture2D layers = track.Body != null && EarthRotation.IsEarth(track.Body.Name) ? PlanetLook.Layers : null;
            if (layers != null)
            {
                flatMap = flatMap != null ? flatMap : new Material(Resources.Load<Shader>("Shaders/MissionView/FlatMap"));
                picture.texture = layers;
                picture.material = flatMap;
                picture.color = Color.white;
                return;
            }

            picture.material = null;
            picture.texture = surface;
            picture.color = surface != null ? new Color(0.72f, 0.74f, 0.78f) : MissionTheme.Line;
        }

        private void ShowStations()
        {
            EventMarks.Clear(stationLayer);
            dots.Clear();
            foreach (GroundStation station in history.Stations)
            {
                if (!station.On || station.BodyIndex != track.BodyIndex)
                {
                    continue;
                }

                RectTransform dot = Dot(stationLayer, MissionTheme.Pass, small ? 3 : 6, MissionTheme.Solid);
                Put(dot, station.Latitude, station.Longitude);
                if (!small)
                {
                    MissionTheme.Label(Beside(dot), station.Name, 12, MissionTheme.Text);
                }

                dots.Add(new KeyValuePair<GroundStation, Image>(station, dot.GetChild(0).GetComponent<Image>()));
            }
        }

        private void ShowBurns()
        {
            EventMarks.Clear(burnLayer);
            if (track.Body == null)
            {
                return;
            }

            foreach (BurnEvent burn in track.Burns)
            {
                int index = history.IndexAt(burn.Start);
                if (!track.Fixed[index].Valid)
                {
                    continue;
                }

                float half = small ? 3 : 5;
                RectTransform mark = MissionTheme.Box(burn.Name, burnLayer, Vector2.zero, Vector2.zero,
                    new Vector2(-half, -half), new Vector2(half, half));
                Vector2 place = PointAt(index);
                Put(mark, place.y, place.x);
                RectTransform square = MissionTheme.Fill("Mark", mark);
                square.localRotation = Quaternion.Euler(0, 0, 45);
                MissionTheme.Paint(square, MissionTheme.Burn);
                if (!small)
                {
                    MissionTheme.Label(MissionTheme.Box("Name", mark, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                            new Vector2(-60, -22), new Vector2(60, -4)), burn.Name, 12, MissionTheme.Burn,
                        TextAlignmentOptions.Midline);
                }
            }
        }

        private static void Put(RectTransform item, double latitude, double longitude)
        {
            item.anchorMin = item.anchorMax = new Vector2((float) (longitude + 180) / 360, (float) (latitude + 90) / 180);
        }

        /// <summary>At most so many points of the ground track between two frames.</summary>
        private List<Vector2> Points(int first, int last, int most)
        {
            List<Vector2> points = new List<Vector2>();
            int step = last - first > most ? (last - first) / most + 1 : 1;
            for (int i = first; i <= last; i += step)
            {
                if (track.Fixed[i].Valid)
                {
                    points.Add(PointAt(i));
                }
            }

            return points;
        }

        private Vector2 PointAt(int index)
        {
            GroundStations.LatitudeLongitude(track.Fixed[index].Meters, track.Body, out double latitude,
                out double longitude);
            return new Vector2((float) longitude, (float) latitude);
        }

        /// <summary>Moves the spacecraft, the bright part of the track and the coverage circles to a frame.</summary>
        public void SetFrame(int index)
        {
            if (track?.Body == null || index == drawnIndex || index >= track.Fixed.Count || !track.Fixed[index].Valid)
            {
                return;
            }

            drawnIndex = index;
            Vec3 here = track.Fixed[index].Meters;
            Vector2 point = PointAt(index);
            Put(craftDot, point.y, point.x);
            bool left = point.x > 130;
            craftText.alignment = left ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            RectTransform name = craftText.rectTransform;
            name.anchorMin = name.anchorMax = new Vector2(left ? 0 : 1, 0.5f);
            name.pivot = new Vector2(left ? 1 : 0, 0.5f);
            name.anchoredPosition = new Vector2(left ? -5 : 5, 0);

            // Half an orbit before and after now
            double half = HalfPeriod(index);
            float width = small ? 1.6f : 2.4f;
            nearTrack.Clear();
            nearTrack.Add(Points(history.IndexAt(history.Times[index] - half), index, 400), MissionTheme.Burn, width);
            nearTrack.Add(Points(index, history.IndexAt(history.Times[index] + half), 400), MissionTheme.Altitude, width);

            coverage.Clear();
            foreach (KeyValuePair<GroundStation, Image> dot in dots)
            {
                GroundStation station = dot.Key;
                double limit = station.OwnMask ?? mask;
                bool seen = GroundStations.Elevation(station, here) >= limit;
                dot.Value.color = seen ? MissionTheme.Pass : MissionTheme.Fade(MissionTheme.Pass, 0.85f);
                double angle = GroundStations.CoverageAngle(station.Position.Length, here.Length, limit);
                if (angle > 0 && (!small || seen))
                {
                    List<Vector2> circle = Circle(station, angle);
                    if (seen)
                    {
                        coverage.AddArea(circle, MissionTheme.Fade(MissionTheme.Pass, 0.2f));
                    }

                    coverage.Add(circle, MissionTheme.Fade(seen ? MissionTheme.Pass : MissionTheme.Text, seen ? 0.95f : 0.3f), 1.5f);
                }
            }
        }

        private double HalfPeriod(int index)
        {
            double radius = track.Fixed[index].Meters.Length;
            double speed = track.SpeedKms[index] * 1e3;
            double energy = speed * speed / 2 - track.Body.Mu / radius;
            double axis = energy < 0 ? -track.Body.Mu / (2 * energy) : radius;
            return Math.PI * Math.Sqrt(axis * axis * axis / track.Body.Mu);
        }

        private static List<Vector2> Circle(GroundStation station, double angle)
        {
            Vec3 up = GroundStations.Direction(station.Latitude, station.Longitude);
            Vec3 side = Vec3.Cross(Math.Abs(up.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0), up);
            side = 1 / side.Length * side;
            Vec3 other = Vec3.Cross(up, side);
            double open = angle * Math.PI / 180;
            List<Vector2> points = new List<Vector2>();
            for (int i = 0; i <= 120; i++)
            {
                double turn = i * Math.PI / 60;
                Vec3 edge = Math.Cos(open) * up + Math.Sin(open) * (Math.Cos(turn) * side + Math.Sin(turn) * other);
                points.Add(new Vector2((float) (Math.Atan2(edge.Y, edge.X) * 180 / Math.PI),
                    (float) (Math.Asin(Math.Max(-1, Math.Min(1, edge.Z))) * 180 / Math.PI)));
            }

            return points;
        }
    }

    /// <summary>The map in a corner of the orbit view, with a button to the large one.</summary>
    public class MapInset
    {
        private const float Width = 268, Header = 26;
        private readonly RectTransform root;
        public readonly TrackMap Map;

        public MapInset(Transform parent, Action enlarge)
        {
            root = MissionTheme.Box("Map inset", parent, new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-Width, 0), new Vector2(0, Width / 2 + Header));
            MissionTheme.Frame(root, true);
            MissionTheme.Label(MissionTheme.Row("Name", root, 4, 18, 12, 60), "Ground track", 12, MissionTheme.Muted);
            ClickRow open = ClickRow.Create(MissionTheme.Box("Open", root, Vector2.one, Vector2.one, new Vector2(-34, -25),
                new Vector2(-1, -1)), "", enlarge, false);
            IconGraphic.Create(MissionTheme.Box("Icon", open.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-6, -6), new Vector2(6, 6)), IconGraphic.Kind.Corners, MissionTheme.Text);
            Map = new TrackMap(MissionTheme.Box("Map", root, Vector2.zero, Vector2.one, Vector2.one,
                new Vector2(-1, -Header)), true);
        }

        public bool Visible
        {
            get => root.gameObject.activeSelf;
            set
            {
                root.gameObject.SetActive(value);
                Map.Redraw();
            }
        }
    }
}
