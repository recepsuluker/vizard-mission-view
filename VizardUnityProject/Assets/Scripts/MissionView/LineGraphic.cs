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
    /// <summary>Draws one line over time. Keeps the highest and lowest value of every pixel column.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class LineGraphic : MaskableGraphic
    {
        private const float Thickness = 1.6f;
        private const float ColumnWidth = 1.5f;
        private RunHistory history;
        private List<float> values;
        private float low, high;

        public void Show(RunHistory newHistory, List<float> newValues, float newLow, float newHigh)
        {
            history = newHistory;
            values = newValues;
            low = newLow;
            high = newHigh;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            if (history == null || values == null || values.Count < 2 || area.width <= 1 || high <= low)
            {
                return;
            }

            double start = history.StartTime, length = history.EndTime - start;
            if (length <= 0)
            {
                return;
            }

            int count = Mathf.Min(values.Count, history.Times.Count);
            Vector2 last = Vector2.zero;
            bool hasLast = false;
            int index = 0;
            while (index < count)
            {
                int column = Column(index, start, length, area.width);
                int lowest = -1, highest = -1;
                for (; index < count && Column(index, start, length, area.width) == column; index++)
                {
                    if (float.IsNaN(values[index]))
                    {
                        continue;
                    }

                    if (lowest < 0 || values[index] < values[lowest])
                    {
                        lowest = index;
                    }

                    if (highest < 0 || values[index] > values[highest])
                    {
                        highest = index;
                    }
                }

                if (lowest < 0)
                {
                    hasLast = false; // A gap in the data is a gap in the line
                    continue;
                }

                Add(mesh, Point(Mathf.Min(lowest, highest), start, length, area), ref last, ref hasLast);
                if (lowest != highest)
                {
                    Add(mesh, Point(Mathf.Max(lowest, highest), start, length, area), ref last, ref hasLast);
                }
            }
        }

        private int Column(int index, double start, double length, float width)
        {
            return (int) ((history.Times[index] - start) / length * width / ColumnWidth);
        }

        private Vector2 Point(int index, double start, double length, Rect area)
        {
            return new Vector2(area.xMin + (float) ((history.Times[index] - start) / length) * area.width,
                area.yMin + (values[index] - low) / (high - low) * area.height);
        }

        private void Add(VertexHelper mesh, Vector2 point, ref Vector2 last, ref bool hasLast)
        {
            Vector2 along = point - last;
            if (hasLast && along.sqrMagnitude > 1e-6f)
            {
                along = along.normalized * (Thickness / 2);
                Vector2 side = new Vector2(-along.y, along.x);
                int first = mesh.currentVertCount;
                mesh.AddVert(last - along + side, color, Vector2.zero);
                mesh.AddVert(point + along + side, color, Vector2.zero);
                mesh.AddVert(point + along - side, color, Vector2.zero);
                mesh.AddVert(last - along - side, color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }

            last = point;
            hasLast = true;
        }
    }
}
