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
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MissionView
{
    /// <summary>Dark look for Vizard's own bars, menus and panels. Changes colors and fonts, not behavior.</summary>
    public static class VizardLook
    {
        private const float BrandWidth = 84, MenuWidth = 82, SkyboxWidth = 124;
        private static TextMeshProUGUI title;

        /// <summary>Right end of Vizard's menus in the menu bar.</summary>
        public static float MenuEnd { get; private set; } = 880;
        // What makes room for the Mission View, with the height or left edge that Vizard gave it
        private static readonly List<KeyValuePair<RectTransform, float>> raised =
            new List<KeyValuePair<RectTransform, float>>();
        private static readonly List<KeyValuePair<RectTransform, float>> aside =
            new List<KeyValuePair<RectTransform, float>>();

        public static void Apply(Transform canvas)
        {
            raised.Clear();
            aside.Clear();
            Transform menuBar = canvas.Find("MenuBar"), playbackBar = canvas.Find("PlaybackControlsBar");
            if (menuBar != null)
            {
                PaintBar(menuBar);
                MenuEnd = BrandWidth + 14;
                foreach (Transform item in menuBar)
                {
                    PaintMenuButton(item);
                    float width = item.name.Contains("Dropdown") ? SkyboxWidth : MenuWidth;
                    ((RectTransform) item).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                    MenuEnd += item.gameObject.activeSelf ? width : 0;
                }

                LayoutGroup layout = menuBar.GetComponent<LayoutGroup>();
                if (layout != null)
                {
                    layout.padding.left = (int) BrandWidth;
                }

                RectTransform brand = MissionTheme.Box("Brand", menuBar, Vector2.zero, new Vector2(0, 1), new Vector2(14, 0),
                    new Vector2(BrandWidth, 0));
                brand.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                MissionTheme.Label(brand, "VIZARD", 13, MissionTheme.Text).characterSpacing = 10;

                RectTransform rect = MissionTheme.Box("Title", menuBar, Vector2.zero, Vector2.one,
                    new Vector2(MenuEnd + 280, 0), new Vector2(-116, 0)); // After the menus and the view tabs
                rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                title = MissionTheme.Label(rect, "", 12, MissionTheme.Muted, TextAlignmentOptions.MidlineRight);
            }

            if (playbackBar != null)
            {
                PaintBar(playbackBar);
                foreach (TextMeshProUGUI text in playbackBar.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    text.font = MissionTheme.TextFont;
                    text.color = MissionTheme.Text;
                }

                TimeSlider slider = playbackBar.GetComponentInChildren<TimeSlider>(true);
                if (slider != null)
                {
                    slider.gameObject.SetActive(false); // The timeline does its work
                }

                // These float above the bar, where the timeline is now
                Raise(playbackBar.Find("DataRateGroup"));
                Raise(playbackBar.Find("FPSDisplay"));
                Raise(playbackBar.Find("PlaybackPauseButton/RangeToTargetGroup"));
            }

            Transform watermark = canvas.Find("VizardWatermark");
            Raise(watermark);
            if (watermark != null)
            {
                watermark.SetAsFirstSibling(); // Behind the ground map
            }

            // The see-through tray of alert icons would catch the clicks on the scene panel
            SetAside(canvas.Find("PanelLayoutCanvas/EventDialogPanels/AlertIconTray"));
            SetAside(canvas.Find("PanelLayoutCanvas/FadingStatusTextBox"));

            // The see-through white panels and drop-down menus have white text: only their background changes
            foreach (FocusPanel panel in canvas.GetComponentsInChildren<FocusPanel>(true))
            {
                Image image = panel.GetComponent<Image>();
                if (image != null && image.color.r > 0.9f && image.color.g > 0.9f && image.color.b > 0.9f &&
                    image.color.a < 0.9f)
                {
                    image.color = MissionTheme.Panel;
                }
            }
        }

        public static void SetTitle(string text)
        {
            if (title != null)
            {
                title.text = text;
            }
        }

        private static void PaintBar(Transform bar)
        {
            Image image = bar.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = null;
                image.color = MissionTheme.Panel;
            }
        }

        private static void PaintMenuButton(Transform item)
        {
            Selectable button = item.GetComponent<Selectable>();
            Image image = item.GetComponent<Image>();
            if (button == null || image == null)
            {
                return;
            }

            image.sprite = null;
            image.color = Color.white; // Multiplied by the state colors below
            ColorBlock colors = button.colors;
            colors.normalColor = colors.selectedColor = MissionTheme.Panel;
            colors.highlightedColor = MissionTheme.Hover;
            colors.pressedColor = MissionTheme.Line;
            colors.colorMultiplier = 1;
            button.colors = colors;
            foreach (Transform child in item)
            {
                TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
                if (text != null)
                {
                    text.font = MissionTheme.TextFont;
                    text.color = MissionTheme.Text;
                }
            }
        }

        private static void Raise(Transform item)
        {
            if (item != null)
            {
                RectTransform rect = (RectTransform) item;
                raised.Add(new KeyValuePair<RectTransform, float>(rect, rect.anchoredPosition.y));
            }
        }

        private static void SetAside(Transform item)
        {
            if (item != null)
            {
                RectTransform rect = (RectTransform) item;
                aside.Add(new KeyValuePair<RectTransform, float>(rect, rect.anchoredPosition.x));
            }
        }

        /// <summary>
        /// Moves what floats above the playback bar to above the timeline, and what is in the upper left corner
        /// to the right of the scene panel.
        /// </summary>
        public static void MakeRoom(float timelineHeight, float scenePanelWidth)
        {
            foreach (KeyValuePair<RectTransform, float> item in aside)
            {
                item.Key.anchoredPosition = new Vector2(item.Value + scenePanelWidth, item.Key.anchoredPosition.y);
            }

            foreach (KeyValuePair<RectTransform, float> item in raised)
            {
                item.Key.anchoredPosition = new Vector2(item.Key.anchoredPosition.x, item.Value + timelineHeight);
            }
        }
    }
}
