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

namespace MissionView
{
    /// <summary>
    /// The time controls under the timeline: jump between events, play and pause, time, speed, picture and video.
    /// Uses Vizard's playback; its own bar stays in place, but is not seen.
    /// </summary>
    public class Transport
    {
        private readonly RectTransform root;
        private readonly IconGraphic play;
        private readonly TextMeshProUGUI time, total, speed;
        private readonly ClickRow record;
        private readonly Recorder recorder;

        public Transport(Transform bar, Recorder recorder, Action<int> jump)
        {
            this.recorder = recorder;
            foreach (Transform item in bar)
            {
                if (item.name == "DataRateGroup" || item.name == "FPSDisplay")
                {
                    continue; // Shown on request from the Time menu
                }

                CanvasGroup group = item.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0;
                group.blocksRaycasts = false;
                Transform range = item.Find("RangeToTargetGroup");
                if (range != null)
                {
                    range.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
                }
            }

            root = MissionTheme.Fill("Transport", bar);
            Sign(12, IconGraphic.Kind.Previous, () => jump(-1));
            RectTransform button = Place(50, 30);
            ClickRow.Create(button, "", () => VizardGUISettings.PlaybackManager.TogglePlaybackPause(), false);
            IconGraphic.Create(MissionTheme.Fill("Disc", button), IconGraphic.Kind.Circle, MissionTheme.Burn);
            play = IconGraphic.Create(MissionTheme.Box("Sign", button, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-5, -6), new Vector2(6, 6)), IconGraphic.Kind.Pause, MissionTheme.Solid);
            Sign(88, IconGraphic.Kind.Next, () => jump(1));
            time = MissionTheme.Label(Place(134, 150), "", 18, MissionTheme.Text, TextAlignmentOptions.MidlineLeft, true);
            total = MissionTheme.Label(Place(278, 140), "", 12, MissionTheme.Muted);

            float right = 12;
            record = Button("Record video", 104, ref right, recorder.ToggleVideo);
            Button("Save image", 92, ref right, recorder.SaveImage);
            right += 10;
            Button("+", 28, ref right, () => VizardGUISettings.PlaybackManager.IncreasePlaybackSpeed());
            speed = MissionTheme.Label(MissionTheme.Box("Speed", root, new Vector2(1, 0), Vector2.one,
                new Vector2(-right - 56, 0), new Vector2(-right, 0)), "", 12, MissionTheme.Text, TextAlignmentOptions.Midline);
            right += 58;
            Button("-", 28, ref right, () => VizardGUISettings.PlaybackManager.DecreasePlaybackSpeed());
        }

        private RectTransform Place(float left, float width)
        {
            return MissionTheme.Box("Item", root, Vector2.zero, new Vector2(0, 1), new Vector2(left, 3),
                new Vector2(left + width, -3));
        }

        private void Sign(float left, IconGraphic.Kind kind, Action clicked)
        {
            RectTransform button = Place(left, 30);
            ClickRow.Create(button, "", clicked, false);
            IconGraphic.Create(MissionTheme.Box("Sign", button, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-6, -5.5f), new Vector2(6, 5.5f)), kind, MissionTheme.Text);
        }

        private ClickRow Button(string text, float width, ref float right, Action clicked)
        {
            RectTransform frame = MissionTheme.Box(text, root, new Vector2(1, 0), Vector2.one,
                new Vector2(-right - width, 5), new Vector2(-right, -5));
            MissionTheme.Frame(frame);
            right += width + 6;
            return ClickRow.Create(MissionTheme.Box("Row", frame, Vector2.zero, Vector2.one, Vector2.one, -Vector2.one),
                text, clicked, false).Center();
        }

        public void Refresh(double now, double end)
        {
            play.Sign = MessageList.PlaybackPaused ? IconGraphic.Kind.Play : IconGraphic.Kind.Pause;
            time.text = "T+ " + MissionTheme.Clock(now);
            total.text = DataManager.IsLiveSim ? "live" : "/ " + MissionTheme.Clock(end);
            total.rectTransform.offsetMin = new Vector2(134 + time.preferredWidth + 10, 3);
            total.rectTransform.offsetMax = new Vector2(134 + time.preferredWidth + 170, -3);
            string text = VizardGUISettings.PlaybackManager.playbackSpeedText.text;
            speed.text = text == "PAUSED" ? "paused" : text;
            record.Text = recorder.Recording ? "Stop  " + MissionTheme.Clock(recorder.Seconds).Substring(3) : "Record video";
            record.Tint = recorder.Recording ? MissionTheme.Alarm : MissionTheme.Text;
        }
    }
}
