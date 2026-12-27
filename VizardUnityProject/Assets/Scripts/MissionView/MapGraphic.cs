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
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MissionView
{
    /// <summary>Lines on a map with longitude across and latitude up. Lines that leave one side come in at the other.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class MapGraphic : MaskableGraphic
    {
        private struct Line
        {
            public List<Vector2> Points; // Longitude, latitude [deg]
            public Color Color;
            public float Width;
        }

        private const int MostVertices = 64000; // Limit of a user interface mesh
        private readonly List<Line> lines = new List<Line>();
        private readonly List<Line> areas = new List<Line>();

        public void Clear()
        {
            lines.Clear();
            areas.Clear();
            SetVerticesDirty();
        }

        public void Add(List<Vector2> points, Color lineColor, float width)
        {
            lines.Add(new Line {Points = points, Color = lineColor, Width = width});
            SetVerticesDirty();
        }

        /// <summary>Fills a round outline. One that crosses the edge of the map or a pole stays empty.</summary>
        public void AddArea(List<Vector2> points, Color areaColor)
        {
            for (int i = 1; i < points.Count; i++)
            {
                if (Mathf.Abs(points[i].x - points[i - 1].x) > 90)
                {
                    return;
                }
            }

            areas.Add(new Line {Points = points, Color = areaColor});
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (Line area in areas)
            {
                Vector2 middle = Vector2.zero;
                foreach (Vector2 point in area.Points)
                {
                    middle += point / area.Points.Count;
                }

                int first = mesh.currentVertCount;
                mesh.AddVert(Place(middle), area.Color, Vector2.zero);
                for (int i = 0; i < area.Points.Count; i++)
                {
                    mesh.AddVert(Place(area.Points[i]), area.Color, Vector2.zero);
                    if (i > 0)
                    {
                        mesh.AddTriangle(first, first + i, first + i + 1);
                    }
                }
            }

            foreach (Line line in lines)
            {
                for (int i = 1; i < line.Points.Count; i++)
                {
                    Vector2 a = line.Points[i - 1], b = line.Points[i];
                    float across = b.x - a.x;
                    if (Mathf.Abs(across) <= 180)
                    {
                        Segment(mesh, a, b, line);
                        continue;
                    }

                    // The short way round crosses the edge of the map
                    float shift = across > 0 ? -360 : 360, edge = across > 0 ? -180 : 180;
                    float part = Mathf.Approximately(b.x + shift, a.x) ? 0 : (edge - a.x) / (b.x + shift - a.x);
                    float latitude = Mathf.Lerp(a.y, b.y, part);
                    Segment(mesh, a, new Vector2(edge, latitude), line);
                    Segment(mesh, new Vector2(-edge, latitude), b, line);
                }
            }
        }

        private void Segment(VertexHelper mesh, Vector2 from, Vector2 to, Line line)
        {
            Vector2 start = Place(from), end = Place(to), along = end - start;
            if (along.sqrMagnitude < 1e-6f || mesh.currentVertCount > MostVertices)
            {
                return;
            }

            along = along.normalized * (line.Width / 2);
            Vector2 side = new Vector2(-along.y, along.x);
            int first = mesh.currentVertCount;
            mesh.AddVert(start - along + side, line.Color, Vector2.zero);
            mesh.AddVert(end + along + side, line.Color, Vector2.zero);
            mesh.AddVert(end + along - side, line.Color, Vector2.zero);
            mesh.AddVert(start - along - side, line.Color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        private Vector2 Place(Vector2 point)
        {
            Rect area = rectTransform.rect;
            return new Vector2(area.xMin + (point.x + 180) / 360 * area.width,
                area.yMin + (point.y + 90) / 180 * area.height);
        }
    }
}
