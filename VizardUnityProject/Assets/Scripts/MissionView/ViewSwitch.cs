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
using UnityEngine;

namespace MissionView
{
    /// <summary>A row of names of which one is on.</summary>
    public class ViewSwitch
    {
        private readonly List<ClickRow> items = new List<ClickRow>();
        public readonly RectTransform Root;

        /// <param name="side">0 to keep it at the left end of the parent, 1 for the right end</param>
        public ViewSwitch(Transform parent, float side, string[] names, float[] widths, Action<int> picked)
        {
            float width = 2;
            foreach (float part in widths)
            {
                width += part;
            }

            Root = MissionTheme.Box(names[0] + " switch", parent, new Vector2(side, 1), new Vector2(side, 1),
                new Vector2(-side * width, -28), new Vector2((1 - side) * width, 0));
            MissionTheme.Frame(Root);
            float left = 1;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                items.Add(ClickRow.Create(MissionTheme.Box(names[i], Root, Vector2.zero, new Vector2(0, 1),
                    new Vector2(left, 1), new Vector2(left + widths[i], -1)), names[i], () => picked(index), false).Center().Filled());
                left += widths[i];
            }
        }

        public void Select(int index)
        {
            for (int i = 0; i < items.Count; i++)
            {
                items[i].On = i == index;
            }
        }
    }
}
