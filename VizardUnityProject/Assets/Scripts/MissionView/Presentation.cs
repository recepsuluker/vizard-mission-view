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
using TMPro;
using UnityEngine;

namespace MissionView
{
    /// <summary>Only the scene, its lines and a small clock, for pictures, videos and talks. Esc or a click on the note ends it.</summary>
    public class Presentation
    {
        private readonly CanvasGroup[] hidden;
        private readonly RectTransform caption;
        private readonly TextMeshProUGUI text, note;
        private float noteEnd;

        public bool On { get; private set; }

        public Presentation(Transform canvas, Transform root, Transform playbackBar)
        {
            Transform menuBar = canvas.Find("MenuBar"), watermark = canvas.Find("VizardWatermark");
            Transform[] items = {menuBar, playbackBar, root, watermark};
            hidden = new CanvasGroup[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null)
                {
                    CanvasGroup group = items[i].GetComponent<CanvasGroup>();
                    hidden[i] = group != null ? group : items[i].gameObject.AddComponent<CanvasGroup>();
                }
            }

            caption = MissionTheme.Box("Presentation", canvas, Vector2.zero, new Vector2(1, 0), new Vector2(24, 16),
                new Vector2(-24, 44));
            text = MissionTheme.Label(MissionTheme.Fill("Clock", caption), "", 15, MissionTheme.Text);
            text.fontMaterial = MissionTheme.OutlinedText;
            RectTransform area = MissionTheme.Box("Leave", caption, new Vector2(1, 0), Vector2.one, new Vector2(-190, 0), Vector2.zero);
            ClickRow.Create(area, "", () => Set(false), false);
            note = MissionTheme.Label(MissionTheme.Fill("Note", area), "Esc ends the presentation", 12, MissionTheme.Muted,
                TextAlignmentOptions.MidlineRight);
            caption.gameObject.SetActive(false);
        }

        public void Set(bool on)
        {
            On = on;
            noteEnd = Time.unscaledTime + 4;
            caption.gameObject.SetActive(on);
            foreach (CanvasGroup group in hidden)
            {
                if (group != null)
                {
                    group.alpha = on ? 0 : 1;
                    group.blocksRaycasts = !on;
                }
            }
        }

        public void Update(RunHistory history, double time)
        {
            if (!On)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Set(false);
                return;
            }

            note.enabled = Time.unscaledTime < noteEnd; // Not in the picture for long
            text.text = "T+ " + MissionTheme.Clock(time) +
                        (history?.Epoch != null ? $"     {history.Epoch.Value.AddSeconds(time):yyyy-MM-dd HH:mm:ss} UTC" : "");
        }
    }
}
