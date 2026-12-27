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
    /// <summary>Attitude of one spacecraft over the run: parameters, rate and where its body axes point.</summary>
    public class AttitudeView
    {
        private static readonly Color[] Axes = {MissionTheme.AxisX, MissionTheme.AxisY, MissionTheme.AxisZ};
        private readonly RectTransform root;
        private readonly TextMeshProUGUI now;
        private readonly ChartPanel parameters, rate, nadir, sun;
        private RunHistory history;
        private SpacecraftTrack track;

        public AttitudeView(RectTransform area, Action<double> seek)
        {
            root = area;
            MissionTheme.Frame(root, true);
            MissionTheme.Heading(root, "ATTITUDE", 10);
            now = MissionTheme.Label(MissionTheme.Row("Now", root, 30, 20, 12, 12), "", 12, MissionTheme.Text);
            string[] names = {"x", "y", "z"};
            parameters = new ChartPanel(Part(0), "ATTITUDE PARAMETERS (MRP)", "", "0.000", Axes, names, seek);
            rate = new ChartPanel(Part(1), "ROTATION RATE", "deg/s", "0.0000", new[] {MissionTheme.Burn}, null, seek);
            nadir = new ChartPanel(Part(2), "BODY AXES TO NADIR", "deg", "0.0", Axes, names, seek);
            sun = new ChartPanel(Part(3), "BODY AXES TO SUN", "deg", "0.0", Axes, names, seek);
        }

        private RectTransform Part(int index)
        {
            RectTransform charts = MissionTheme.Box("Charts", root, Vector2.zero, Vector2.one, Vector2.zero,
                new Vector2(0, -56));
            return MissionTheme.Box("Chart", charts, new Vector2(0, 1 - (index + 1) / 4f), new Vector2(1, 1 - index / 4f),
                Vector2.zero, Vector2.zero);
        }

        public bool Visible
        {
            get => root.gameObject.activeSelf;
            set => root.gameObject.SetActive(value);
        }

        public void Show(RunHistory newHistory, SpacecraftTrack newTrack)
        {
            history = newHistory;
            track = newTrack;
            parameters.Show(history, track, track.Attitude);
            rate.Show(history, track, track.RateDegS);
            nadir.Show(history, track, track.NadirAngles);
            sun.Show(history, track, track.SunAngles);
        }

        public void SetTime(float fraction, int index)
        {
            if (!Visible || track == null || index >= track.RateDegS.Count)
            {
                return;
            }

            foreach (ChartPanel chart in new[] {parameters, rate, nadir, sun})
            {
                chart.SetTime(fraction);
            }

            now.text = $"MRP  {Value(track.Attitude[0][index])}  {Value(track.Attitude[1][index])}  " +
                       $"{Value(track.Attitude[2][index])}     Rate  {MissionTheme.Number(track.RateDegS[index], "0.0000")} deg/s";
        }

        private static string Value(float value)
        {
            return MissionTheme.Number(value, "0.0000");
        }
    }
}
