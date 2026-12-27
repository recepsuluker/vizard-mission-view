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
using UnityEngine.UI;

namespace MissionView
{
    /// <summary>Colors, fonts and small building blocks of the Mission View.</summary>
    public static class MissionTheme
    {
        public static readonly Color Panel = Hex(0x0b1018, 0.97f);
        public static readonly Color Line = Hex(0x1c2633);
        public static readonly Color Hover = Hex(0x223044);
        public static readonly Color Text = Hex(0xe6edf5);
        public static readonly Color Muted = Hex(0x93a4b8);
        public static readonly Color Burn = Hex(0xffb547);
        public static readonly Color Altitude = Hex(0x7cc4ff);
        public static readonly Color Speed = Hex(0x5ee0b8);
        public static readonly Color Eclipse = Hex(0x6f93d8);
        public static readonly Color Pass = Speed;
        public static readonly Color Alarm = Hex(0xff6b6b);
        public static readonly Color AxisX = Alarm, AxisY = Speed, AxisZ = Altitude;
        public static readonly Color Solid = Hex(0x0b1018);
        public static readonly Color Clear = new Color(0, 0, 0, 0);

        private static TMP_FontAsset textFont, numberFont;

        public static TMP_FontAsset TextFont => textFont != null ? textFont : textFont = LoadFont("SpaceGrotesk-Medium");

        public static TMP_FontAsset NumberFont =>
            numberFont != null ? numberFont : numberFont = LoadFont("JetBrainsMono-Regular");

        private static Material outlined;

        /// <summary>Text with a dark edge, to be read on top of the 3-D scene.</summary>
        public static Material OutlinedText
        {
            get
            {
                if (outlined == null)
                {
                    outlined = new Material(TextFont.material);
                    outlined.EnableKeyword("OUTLINE_ON");
                    outlined.SetFloat(ShaderUtilities.ID_FaceDilate, 0.18f);
                    outlined.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
                    outlined.SetColor(ShaderUtilities.ID_OutlineColor, Hex(0x05080d));
                }

                return outlined;
            }
        }

        private static Color Hex(int rgb, float alpha = 1)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
        }

        public static Color Fade(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        private static TMP_FontAsset LoadFont(string name)
        {
            Font font = Resources.Load<Font>("Fonts/MissionView/" + name);
            TMP_FontAsset asset = null;
            if (font != null)
            {
                try
                {
                    asset = TMP_FontAsset.CreateFontAsset(font);
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"Mission View: could not use the font {name}: {error.Message}");
                }
            }

            return asset != null ? asset : TMP_Settings.defaultFontAsset;
        }

        /// <summary>A rectangle placed by anchors; offsets are from the lower left and upper right anchors.</summary>
        public static RectTransform Box(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject item = new GameObject(name, typeof(RectTransform)) {layer = parent.gameObject.layer};
            RectTransform rect = (RectTransform) item.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        /// <summary>A rectangle across the parent's width, measured from its top edge.</summary>
        public static RectTransform Row(string name, Transform parent, float top, float height, float left = 0,
            float right = 0)
        {
            return Box(name, parent, new Vector2(0, 1), Vector2.one, new Vector2(left, -top - height),
                new Vector2(-right, -top));
        }

        public static RectTransform Fill(string name, Transform parent)
        {
            return Box(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public static Image Paint(RectTransform rect, Color color, bool blocksMouse = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksMouse;
            return image;
        }

        /// <summary>A disc that fills the rectangle. An Image, so that its color can be changed as one.</summary>
        public static Image Round(RectTransform rect, Color color)
        {
            Image image = Paint(rect, color);
            image.sprite = Disc;
            return image;
        }

        private static Sprite disc;

        private static Sprite Disc
        {
            get
            {
                if (disc == null)
                {
                    const int size = 64;
                    Color32[] pixels = new Color32[size * size];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        float x = i % size - (size - 1) / 2f, y = i / size - (size - 1) / 2f;
                        float edge = Mathf.Clamp01(size / 2f - 1 - Mathf.Sqrt(x * x + y * y));
                        pixels[i] = new Color(1, 1, 1, edge);
                    }

                    Texture2D picture = new Texture2D(size, size, TextureFormat.RGBA32, true);
                    picture.SetPixels32(pixels);
                    picture.Apply();
                    disc = Sprite.Create(picture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                }

                return disc;
            }
        }

        /// <summary>Panel with a one-pixel border. Blocks the mouse, so dragging on it does not turn the camera.</summary>
        public static void Frame(RectTransform rect, bool solid = false)
        {
            Paint(rect, solid ? Solid : Panel, true);
            Vector2 zero = Vector2.zero, one = Vector2.one;
            Paint(Box("Top", rect, new Vector2(0, 1), one, new Vector2(0, -1), zero), Line);
            Paint(Box("Bottom", rect, zero, new Vector2(1, 0), zero, new Vector2(0, 1)), Line);
            Paint(Box("Left", rect, zero, new Vector2(0, 1), zero, new Vector2(1, 0)), Line);
            Paint(Box("Right", rect, new Vector2(1, 0), one, new Vector2(-1, 0), zero), Line);
        }

        public static TextMeshProUGUI Label(RectTransform rect, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool number = false)
        {
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            // The dotted zero of the number font looks like an 8 when it is small
            label.font = number && size >= 18 ? NumberFont : TextFont;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false; // Names come from the recording
            label.parseCtrlCharacters = false; // "\r" in a path is not a line break
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        public static TextMeshProUGUI Heading(Transform parent, string text, float top, float left = 12)
        {
            TextMeshProUGUI label = Label(Row(text, parent, top, 16, left, 12), text, 11, Muted);
            label.characterSpacing = 4;
            return label;
        }

        /// <summary>Run time as hh:mm:ss, with days in front on long runs.</summary>
        public static string Clock(double seconds)
        {
            long total = (long) Math.Floor(Math.Abs(seconds) + 1e-6);
            string clock = $"{total / 3600 % 24:00}:{total / 60 % 60:00}:{total % 60:00}";
            return (seconds < 0 && total > 0 ? "-" : "") + (total >= 86400 ? $"{total / 86400}d " : "") + clock;
        }

        public static string Capital(string name)
        {
            return string.IsNullOrEmpty(name) ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        public static string Latitude(double value)
        {
            return Number(Math.Abs(value), "0.0") + "° " + (value < 0 ? "S" : "N");
        }

        public static string Longitude(double value)
        {
            return Number(Math.Abs(value), "0.0") + "° " + (value < 0 ? "W" : "E");
        }

        public static string Number(double value, string format)
        {
            return double.IsNaN(value) || double.IsInfinity(value)
                ? "-"
                : value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
