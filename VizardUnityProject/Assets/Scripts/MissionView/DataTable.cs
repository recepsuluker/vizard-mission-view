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
    /// <summary>A table with a fixed header and rows that scroll and can be clicked.</summary>
    public class DataTable
    {
        public struct Row
        {
            public string[] Cells;
            public Color Mark; // Color of the small square in front of the row
            public Action Clicked;
        }

        private const float RowHeight = 22, MarkWidth = 24;
        private const int MostRows = 500; // More rows are only in the exported file
        private readonly RectTransform root, content;
        private readonly float[] edges;
        private readonly TextMeshProUGUI empty;

        /// <param name="widths">Relative widths of the columns</param>
        public DataTable(RectTransform area, string[] titles, float[] widths)
        {
            root = area;
            edges = new float[widths.Length + 1];
            float total = 0;
            foreach (float width in widths)
            {
                total += width;
            }

            for (int i = 0; i < widths.Length; i++)
            {
                edges[i + 1] = edges[i] + widths[i] / total;
            }

            RectTransform header = MissionTheme.Row("Header", root, 0, RowHeight);
            Fill(header, titles, MissionTheme.Muted);
            MissionTheme.Paint(MissionTheme.Row("Rule", root, RowHeight, 1), MissionTheme.Line);

            RectTransform view = MissionTheme.Box("View", root, Vector2.zero, Vector2.one, Vector2.zero,
                new Vector2(0, -RowHeight - 1));
            MissionTheme.Paint(view, MissionTheme.Clear, true);
            view.gameObject.AddComponent<RectMask2D>();
            content = MissionTheme.Row("Rows", view, 0, 0);
            content.pivot = new Vector2(0.5f, 1);
            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = RowHeight;
            empty = MissionTheme.Label(MissionTheme.Row("Empty", view, 6, RowHeight, 12, 12), "", 12, MissionTheme.Muted);
        }

        public void Show(List<Row> rows, string emptyText)
        {
            EventMarks.Clear(content);
            empty.text = rows.Count == 0 ? emptyText : "";
            int count = Mathf.Min(rows.Count, MostRows);
            content.sizeDelta = new Vector2(0, count * RowHeight);
            content.anchoredPosition = Vector2.zero;
            for (int i = 0; i < count; i++)
            {
                Row row = rows[i];
                RectTransform rect = MissionTheme.Row("Row", content, i * RowHeight, RowHeight);
                if (row.Clicked != null)
                {
                    ClickRow.Create(rect, "", row.Clicked, false);
                }

                if (row.Mark.a > 0)
                {
                    MissionTheme.Paint(MissionTheme.Box("Mark", rect, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                        new Vector2(12, -4), new Vector2(20, 4)), row.Mark);
                }

                Fill(rect, row.Cells, MissionTheme.Text);
            }
        }

        private void Fill(RectTransform row, string[] cells, Color color)
        {
            RectTransform area = MissionTheme.Box("Cells", row, Vector2.zero, Vector2.one, new Vector2(MarkWidth, 0),
                new Vector2(-12, 0));
            for (int i = 0; i < cells.Length; i++)
            {
                RectTransform cell = MissionTheme.Box("Cell", area, new Vector2(edges[i], 0), new Vector2(edges[i + 1], 1),
                    new Vector2(4, 0), Vector2.zero);
                MissionTheme.Label(cell, cells[i], 11, color,
                    i == 0 ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
            }
        }
    }
}
