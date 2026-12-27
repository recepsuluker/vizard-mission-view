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
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MissionView
{
    /// <summary>
    /// A clickable row. Not a Unity Button on purpose: a selected Button switches off Vizard's hot keys.
    /// </summary>
    public class ClickRow : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Clicked;
        private Image background;
        private TextMeshProUGUI label;
        private TextMeshProUGUI note;
        private Image mark;
        private Image underline;
        private Color rest = MissionTheme.Clear;
        private bool filled;

        public static ClickRow Create(RectTransform rect, string text, Action clicked, bool withMark = true)
        {
            ClickRow row = rect.gameObject.AddComponent<ClickRow>();
            row.background = MissionTheme.Paint(rect, MissionTheme.Clear, true);
            row.label = MissionTheme.Label(
                MissionTheme.Box("Label", rect, Vector2.zero, Vector2.one, new Vector2(withMark ? 26 : 12, 0),
                    new Vector2(-8, 0)), text, 12, MissionTheme.Text);
            if (withMark)
            {
                row.mark = MissionTheme.Paint(
                    MissionTheme.Box("Mark", rect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -4),
                        new Vector2(20, 4)), MissionTheme.Line);
            }

            row.Clicked = clicked;
            return row;
        }

        public string Text
        {
            set => label.text = value;
        }

        public Color Tint
        {
            set => label.color = value;
        }

        public ClickRow Center()
        {
            label.alignment = TextAlignmentOptions.Midline;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            return this;
        }

        /// <summary>Shows that the row is on by a line under it.</summary>
        public ClickRow Underlined()
        {
            underline = MissionTheme.Paint(MissionTheme.Box("Underline", transform, Vector2.zero, new Vector2(1, 0),
                new Vector2(10, 0), new Vector2(-10, 2)), MissionTheme.Burn);
            return this;
        }

        /// <summary>Shows that the row is on by a lighter background.</summary>
        public ClickRow Filled()
        {
            filled = true;
            return this;
        }

        /// <summary>Small text at the right end of the row.</summary>
        public string Note
        {
            set
            {
                if (note == null)
                {
                    note = MissionTheme.Label(
                        MissionTheme.Box("Note", transform, new Vector2(0.5f, 0), Vector2.one, Vector2.zero,
                            new Vector2(-10, 0)), "", 11, MissionTheme.Muted, TextAlignmentOptions.MidlineRight);
                }

                note.text = value;
            }
        }

        public bool On
        {
            set
            {
                label.color = value ? MissionTheme.Text : MissionTheme.Muted;
                if (mark != null)
                {
                    mark.color = value ? MissionTheme.Burn : MissionTheme.Line;
                }

                if (underline != null)
                {
                    underline.enabled = value;
                }

                if (filled)
                {
                    rest = value ? MissionTheme.Hover : MissionTheme.Clear;
                    background.color = rest;
                }
            }
        }

        public void OnPointerClick(PointerEventData data)
        {
            Clicked?.Invoke();
        }

        public void OnPointerEnter(PointerEventData data)
        {
            background.color = MissionTheme.Hover;
        }

        public void OnPointerExit(PointerEventData data)
        {
            background.color = rest;
        }

        private void OnDisable()
        {
            background.color = rest; // A hidden row does not notice the mouse leaving
        }
    }
}
