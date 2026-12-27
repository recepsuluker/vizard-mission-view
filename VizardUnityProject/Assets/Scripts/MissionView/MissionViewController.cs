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
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VizProtobufferMessage;

namespace MissionView
{
    /// <summary>
    /// Mission View: orbital state, charts, maps, attitude, burns and an event timeline on top of Vizard's main
    /// scene, with a new look for its bars, the Earth and the default spacecraft. Builds everything at run time and is
    /// added when the main scene loads, so Vizard's own scenes and prefabs stay unchanged.
    /// </summary>
    public class MissionViewController : MonoBehaviour
    {
        private const float MenuBarHeight = 26, PlaybackBarHeight = 36, Gap = 8;
        private const float LeftWidth = 176, RightWidth = 272, StateHeight = 236, KeyHeight = 20;
        private const float RightHeight = StateHeight + 2 * ChartPanel.Height + KeyHeight;
        private const int MostStations = 6;
        private const float LeastScale = 0.85f; // Screen pixels per unit below which the text is hard to read

        private enum View { Orbit, Ground, Attitude, DeltaV }

        // Kept when another recording is opened
        private static bool panelsHidden;
        private static View view = View.Orbit;
        private static double mask = 10; // [deg] Lowest elevation of a pass
        private static bool clouds = true, showSun = true;

        private RectTransform root, leftPanel, rightPanel, showButton, center;
        private GroundView groundView;
        private DeltaVView deltaVView;
        private AttitudeView attitudeView;
        private RectTransform orbitView, burnTable;
        private ViewSwitch frameSwitch, focusSwitch;
        private MapInset inset;
        private SceneOverlay overlay;
        private readonly PlanetLook planetLook = new PlanetLook();
        private Transport transport;
        private Recorder recorder;
        private Presentation presentation;
        private TextMeshProUGUI notice;
        private float noticeEnd;
        private bool opened; // True once the first view of the recording is set
        private readonly Dictionary<View, ClickRow> tabs = new Dictionary<View, ClickRow>();
        private readonly Dictionary<GroundStation, ClickRow> stationRows = new Dictionary<GroundStation, ClickRow>();
        private List<PassEvent> passes = new List<PassEvent>();
        private EventTimeline timeline;
        private ChartPanel altitudeChart, speedChart;
        private TextMeshProUGUI craftName, altitudeText, speedText, latitudeText, longitudeText;
        private readonly TextMeshProUGUI[] elementTexts = new TextMeshProUGUI[5];
        private readonly List<KeyValuePair<GameObject, ClickRow>> targetRows =
            new List<KeyValuePair<GameObject, ClickRow>>();
        private readonly List<KeyValuePair<Func<bool>, ClickRow>> layerRows =
            new List<KeyValuePair<Func<bool>, ClickRow>>();

        private Task<RunHistory> reading;
        private RunHistory history;
        private SpacecraftTrack track;
        private ViewMenuMethods viewMenu;
        private float nextRefresh, nextSeek, nextLiveScan;
        private int seekIndex = -1;
        private float shownWidth;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= AddTo;
            SceneManager.sceneLoaded += AddTo;
        }

        private static void AddTo(Scene scene, LoadSceneMode mode)
        {
            // Not in VR, and not when Vizard only renders images for a simulation
            if (scene.name == "VizardMainScene" && !DataManager.InNoDisplayMode && VizardGUISettings.GUICanvas != null)
            {
                new GameObject("MissionView").AddComponent<MissionViewController>();
            }
        }

        private void Start()
        {
            Transform canvas = VizardGUISettings.GUICanvas.transform;
            viewMenu = canvas.GetComponentInChildren<ViewMenuMethods>(true);
            CameraFrame.Reset();
            SunLight.Reset();
            // Above the labels of the 3-D scene, below Vizard's own panels and menus
            Transform panels = canvas.Find("PanelLayoutCanvas");
            overlay = MissionTheme.Fill("MissionOverlay", canvas).gameObject.AddComponent<SceneOverlay>();
            overlay.raycastTarget = false;
            overlay.transform.SetSiblingIndex(panels != null ? panels.GetSiblingIndex() : 0);
            root = MissionTheme.Fill("MissionView", canvas);
            root.SetSiblingIndex(overlay.transform.GetSiblingIndex() + 1);
            recorder = gameObject.AddComponent<Recorder>();
            recorder.Said = Say;

            VizardLook.Apply(canvas);
            FitToWindow();
            BuildLeftPanel();
            BuildRightPanel();
            timeline = new EventTimeline(root, 0, SeekTo);
            BuildShowButton();
            BuildViews();
            BuildTabs(canvas);
            Transform playbackBar = canvas.Find("PlaybackControlsBar");
            if (playbackBar != null)
            {
                transport = new Transport(playbackBar, recorder, Jump);
            }

            presentation = new Presentation(canvas, root, playbackBar);
            BuildNotice();
            DressSpacecraft();
            SetPanelsHidden(panelsHidden);
            ShowView(view);
            StartReading();
        }

        private void StartReading()
        {
            List<BodyInfo> bodies = new List<BodyInfo>();
            foreach (VizMessage.Types.CelestialBody body in MessageList.FirstMessage.CelestialBodies)
            {
                // Bodies that Vizard knows may leave out their size and mass
                bodies.Add(new BodyInfo
                {
                    Name = body.BodyName,
                    Mu = (body.Mu > 0 ? body.Mu : CelestialBodyStateUtilities.GetMu(body.BodyName)) * 1e9,
                    Radius = body.RadiusEq > 0
                        ? body.RadiusEq * 1e3
                        : CelestialBodyStateUtilities.GetCelestialBodyRadiusInMeters(body.BodyName)
                });
            }

            if (DataManager.IsLiveSim)
            {
                history = new RunHistory(bodies);
                timeline.Message("Waiting for the simulation...");
            }
            else
            {
                string path = DataManager.FilePath;
                reading = Task.Run(() => RunHistory.FromFile(path, bodies));
            }
        }

        /// <summary>
        /// Fills the space between the menu bar and the playback bar. Vizard scales its interface with the
        /// window height; in a small window the Mission View is drawn larger, as far as it fits.
        /// </summary>
        private void FitToWindow()
        {
            RectTransform canvas = (RectTransform) root.parent;
            Vector2 space = canvas.rect.size - new Vector2(0, MenuBarHeight + PlaybackBarHeight);
            float fits = space.y / (RightHeight + EventTimeline.Height + 2 * Gap);
            float wanted = LeastScale / Mathf.Max(canvas.localScale.x, 0.01f);
            float scale = Mathf.Max(1, Mathf.Min(wanted, fits));
            Vector2 size = space / scale - canvas.rect.size;
            if ((root.sizeDelta - size).sqrMagnitude < 0.01f && Mathf.Approximately(root.localScale.x, scale))
            {
                return;
            }

            root.localScale = new Vector3(scale, scale, 1);
            root.sizeDelta = size;
            root.anchoredPosition = new Vector2(0, (PlaybackBarHeight - MenuBarHeight) / 2);
            VizardLook.MakeRoom(EventTimeline.Height * scale, (Gap + LeftWidth) * scale);
        }

        private void Update()
        {
            FitToWindow();
            if (reading != null && reading.IsCompleted)
            {
                FinishReading();
            }

            if (DataManager.IsLiveSim)
            {
                CollectLiveMessage();
            }

            if (seekIndex >= 0 && Time.unscaledTime >= nextSeek)
            {
                // A jump in a long recording reloads Vizard's message buffer: not on every mouse move
                nextSeek = Time.unscaledTime + 0.1f;
                float fraction = (seekIndex + 0.5f) / MessageList.TimestepsTotal;
                seekIndex = -1;
                VizardGUISettings.PlaybackManager.SetArchiveFraction(fraction);
            }

            if (track != null)
            {
                float fraction = EventMarks.Fraction(history, CurrentTime());
                timeline.SetTime(fraction);
                altitudeChart.SetTime(fraction);
                speedChart.SetTime(fraction);
                int index = history.IndexAt(CurrentTime());
                groundView.SetFrame(index);
                attitudeView.SetTime(fraction, index);
                if (inset.Visible)
                {
                    inset.Map.SetFrame(index);
                }

                if (!Mathf.Approximately(shownWidth, root.rect.width))
                {
                    ShowTrack(); // The window changed its size: place the labels again
                }
            }

            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.1f;
                Refresh();
            }
        }

        private void LateUpdate()
        {
            if (MainCameraUtilities.CameraTarget == null || !DataManager.FirstMessageDisplayed)
            {
                return;
            }

            SunLight.Update(showSun ? history?.Epoch : null);
            planetLook.Clouds = clouds;
            planetLook.Update();
            presentation.Update(history, CurrentTimeOrZero());
            if (track == null)
            {
                return;
            }

            if (!opened && VizardGUISettings.AssetLoadingComplete)
            {
                opened = true;
                VizMessage.Types.VizSettingsPb settings = MessageList.FirstMessage.Settings;
                if (settings == null || string.IsNullOrEmpty(settings.MainCameraTarget))
                {
                    ShowPlanet(); // The whole orbit first, unless the script chose a target
                }
            }

            if (view == View.Orbit || presentation.On)
            {
                overlay.Draw(history.IndexAt(CurrentTime()));
            }
            else
            {
                overlay.Hide();
            }
        }

        private double CurrentTimeOrZero()
        {
            return history != null && history.Times.Count > 0 ? CurrentTime() : 0;
        }

        /// <summary>Jumps to the next or the previous burn, eclipse or pass.</summary>
        private void Jump(int direction)
        {
            if (track == null)
            {
                return;
            }

            List<double> times = new List<double> {history.StartTime, history.EndTime};
            foreach (BurnEvent burn in track.Burns)
            {
                times.Add(burn.Start);
            }

            foreach (TimeSpanEvent span in track.Eclipses)
            {
                times.Add(span.Start);
                times.Add(span.End);
            }

            foreach (PassEvent pass in passes)
            {
                times.Add(pass.Start);
            }

            times.Sort();
            // While it plays, the last event is already a little behind
            double now = CurrentTime(), margin = MessageList.PlaybackPaused ? 0 : 0.01 * (history.EndTime - history.StartTime);
            int found = direction > 0
                ? times.FindIndex(time => time > now + 1e-6)
                : times.FindLastIndex(time => time < now - margin - 1e-6);
            if (found >= 0)
            {
                SeekTo(times[found]);
            }
        }

        private static void DressSpacecraft()
        {
            CraftModel.ReplaceDefaults();
            VizMessage.Types.VizSettingsPb settings = MessageList.FirstMessage.Settings;
            if (settings == null || settings.SpacecraftSizeMultiplier <= 0)
            {
                SpacecraftStateUtilities.DefaultLocalViewSpacecraftScale = 3; // Next to a planet it is drawn much too large
            }

            foreach (GameObject line in SpacecraftStateUtilities.SpacecraftOrbitLinesList)
            {
                OsculatingOrbitLine orbit = line.GetComponent<OsculatingOrbitLine>();
                if (orbit != null)
                {
                    orbit.osculatingOrbitLinePlotter.lineColor = MissionTheme.Altitude; // A color from the script wins
                }
            }
        }

        private void BuildNotice()
        {
            RectTransform rect = MissionTheme.Box("Notice", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(-260, EventTimeline.Height + 10), new Vector2(260, EventTimeline.Height + 34));
            MissionTheme.Frame(rect, true);
            notice = MissionTheme.Label(MissionTheme.Box("Text", rect, Vector2.zero, Vector2.one, new Vector2(10, 0),
                new Vector2(-10, 0)), "", 11, MissionTheme.Text, TextAlignmentOptions.Midline);
            rect.gameObject.SetActive(false);
        }

        private void Say(string text)
        {
            Debug.Log("Mission View: " + text);
            notice.text = text;
            notice.transform.parent.gameObject.SetActive(true);
            noticeEnd = Time.unscaledTime + 6;
        }

        private void FinishReading()
        {
            Task<RunHistory> finished = reading;
            reading = null;
            if (finished.IsFaulted)
            {
                Exception error = finished.Exception.GetBaseException();
                timeline.Message("The charts could not be read: " + error.Message);
                Debug.LogWarning("Mission View: " + error);
                return;
            }

            history = finished.Result;
            if (history.Times.Count != MessageList.TimestepsTotal)
            {
                Debug.LogWarning($"Mission View read {history.Times.Count} frames, Vizard {MessageList.TimestepsTotal}.");
            }

            if (!SelectTrack())
            {
                timeline.Message("This recording has no spacecraft");
            }
        }

        private void CollectLiveMessage()
        {
            VizMessage message = MessageList.CurrentMessage;
            if (message?.CurrentTime == null ||
                history.Times.Count > 0 && message.CurrentTime.SimTimeElapsed / 1e9 <= history.EndTime)
            {
                return;
            }

            history.Append(message);
            if (Time.unscaledTime >= nextLiveScan && history.Times.Count > 2)
            {
                nextLiveScan = Time.unscaledTime + 2;
                history.FindEvents();
                if (!SelectTrack())
                {
                    timeline.Message("The simulation has no spacecraft");
                }
                else
                {
                    ShowTrack();
                }
            }
        }

        private double CurrentTime()
        {
            int index = MessageList.CurrentIndex;
            return !DataManager.IsLiveSim && index < history.Times.Count
                ? history.Times[index]
                : MessageList.CurrentMessage.CurrentTime.SimTimeElapsed / 1e9;
        }

        private void SeekTo(double time)
        {
            // A live run has no complete history to jump in
            if (!DataManager.IsLiveSim && history != null && VizardGUISettings.AssetLoadingComplete)
            {
                seekIndex = Mathf.Min(history.NearestIndex(time), MessageList.TimestepsTotal - 1);
            }
        }

        /// <summary>Follows the camera target if it is a spacecraft. Returns false without any spacecraft.</summary>
        private bool SelectTrack()
        {
            if (history == null || history.Tracks.Count == 0)
            {
                return false;
            }

            string target = MainCameraUtilities.CameraTarget != null ? MainCameraUtilities.CameraTarget.name : "";
            SpacecraftTrack selected = history.Tracks.Find(item => item.Name == target) ?? track ?? history.Tracks[0];
            if (selected != track)
            {
                track = selected;
                CameraFrame.CraftIndex = track.MessageIndex;
                CameraFrame.BodyIndex = track.BodyIndex;
                ShowTrack();
            }

            return true;
        }

        private void ShowTrack()
        {
            shownWidth = root.rect.width;
            passes = GroundStations.Passes(history, track, mask);
            craftName.text = track.Body != null ? $"{track.Name} · {MissionTheme.Capital(track.Body.Name)}" : track.Name;
            timeline.Show(history, track, passes);
            Texture surface = Surface();
            groundView.Show(history, track, passes, mask, surface);
            inset.Map.Show(history, track, mask, surface);
            overlay.Show(history, track, passes, mask);
            deltaVView.Show(track);
            attitudeView.Show(history, track);
            ShowBurnTable();
            ShowStationRows();
            altitudeChart.Show(history, track, track.AltitudeKm);
            speedChart.Show(history, track, track.SpeedKms);
        }

        private void Refresh()
        {
            if (notice.transform.parent.gameObject.activeSelf && Time.unscaledTime > noticeEnd)
            {
                notice.transform.parent.gameObject.SetActive(false);
            }

            if (history != null && history.Times.Count > 0)
            {
                ShowTitle();
                transport?.Refresh(CurrentTime(), history.EndTime);
            }

            if (MainCameraUtilities.CameraTarget != null)
            {
                bool onCraft = MainCameraUtilities.CameraTargetIsSpacecraftOrEffector;
                frameSwitch.Select((int) CameraFrame.Kind);
                focusSwitch.Select(CameraFrame.FreeLook ? 2 : onCraft ? 1 : 0);
            }

            foreach (KeyValuePair<GameObject, ClickRow> row in targetRows)
            {
                row.Value.On = row.Key != null && row.Key == MainCameraUtilities.CameraTarget;
            }

            foreach (KeyValuePair<Func<bool>, ClickRow> row in layerRows)
            {
                row.Value.On = row.Key(); // Also changed by the menu and the hot keys
            }

            if (!DataManager.IsLiveSim || history.Times.Count > 2)
            {
                SelectTrack();
            }

            OrbitState? now = track != null ? RunHistory.StateIn(MessageList.CurrentMessage, track) : null;
            if (now == null)
            {
                return;
            }

            OrbitState state = now.Value;
            altitudeText.text = MissionTheme.Number(state.AltitudeKm, "0.0");
            speedText.text = MissionTheme.Number(state.SpeedKms, "0.000");
            elementTexts[0].text = MissionTheme.Number(state.PeriapsisKm, "0.0") + " km";
            elementTexts[1].text = state.Bound ? MissionTheme.Number(state.ApoapsisKm, "0.0") + " km" : "escape";
            elementTexts[2].text = MissionTheme.Number(state.Eccentricity, "0.00000");
            elementTexts[3].text = MissionTheme.Number(state.InclinationDeg, "0.00") + "°";
            elementTexts[4].text = state.Bound ? MissionTheme.Clock(state.PeriodS) : "-";
            FixedPoint ground = track.Fixed[history.IndexAt(CurrentTime())];
            GroundStations.LatitudeLongitude(ground.Meters, track.Body, out double latitude, out double longitude);
            latitudeText.text = MissionTheme.Latitude(latitude);
            longitudeText.text = MissionTheme.Longitude(longitude);
        }

        private void ShowTitle()
        {
            string name = history.ScriptName ?? Path.GetFileName(DataManager.FilePath);
            VizardLook.SetTitle(history.Epoch.HasValue
                ? $"{name} · {history.Epoch.Value.AddSeconds(CurrentTime()):yyyy-MM-dd HH:mm:ss} UTC"
                : name);
        }

        /// <summary>Lists what the scene holds. Built again when the recording gave the ground stations.</summary>
        private void BuildLeftPanel()
        {
            if (leftPanel != null)
            {
                Destroy(leftPanel.gameObject);
                targetRows.Clear();
                layerRows.Clear();
                stationRows.Clear();
            }

            leftPanel = MissionTheme.Box("Scene panel", root, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(Gap, -400), new Vector2(Gap + LeftWidth, -Gap));
            leftPanel.gameObject.SetActive(!panelsHidden);
            MissionTheme.Frame(leftPanel);
            float top = 10;
            MissionTheme.Heading(leftPanel, "SCENE", top);
            top += 22;
            int rest = AddTargets(SpacecraftStateUtilities.ParentSpacecraftList, 6, ref top) +
                       AddTargets(CelestialBodyStateUtilities.CelestialBodiesList, 5, ref top);
            if (rest > 0)
            {
                More($"{rest} more in Cameras", ref top);
            }

            if (history?.Epoch != null && !CelestialBodyStateUtilities.SunMsgAvailable)
            {
                ClickRow.Create(MissionTheme.Row("Sun", leftPanel, top, 22, 1, 1), "Sun", FaceSun).On = false;
                top += 22;
            }

            if (history != null && history.Stations.Count > 0)
            {
                Section("GROUND STATIONS", ref top);
                for (int i = 0; i < history.Stations.Count && i < MostStations; i++)
                {
                    GroundStation station = history.Stations[i];
                    stationRows[station] = ClickRow.Create(MissionTheme.Row(station.Name, leftPanel, top, 22, 1, 1),
                        station.Name, () =>
                        {
                            station.On = !station.On;
                            ShowTrack();
                        });
                    top += 22;
                }

                if (history.Stations.Count > MostStations)
                {
                    More($"{history.Stations.Count - MostStations} more", ref top);
                }
            }

            Section("LAYERS", ref top);
            if (!SpacecraftStateUtilities.SpacecraftMsgOnly)
            {
                AddLayer("Orbit line", () => VizardGUISettings.OsculatingOrbitLinesVisible,
                    on => VizardGUISettings.OsculatingOrbitLinesVisible = on, ref top);
                AddLayer("Flown path", () => overlay.Path, on => overlay.Path = on, ref top);
                AddLayer("Ground track", () => overlay.GroundTrack, on => overlay.GroundTrack = on, ref top);
                AddLayer("Eclipse shading", () => overlay.Eclipses, on =>
                {
                    overlay.Eclipses = TrackMap.ShowEclipses = on;
                    if (track != null)
                    {
                        ShowTrack();
                    }
                }, ref top);
                AddLayer("Velocity vector", () => overlay.Velocity, on => overlay.Velocity = on, ref top);
                AddLayer("Station cones", () => overlay.Cones, on => overlay.Cones = on, ref top);
                AddLayer("Hill frame", () => VizardGUISettings.ShowHillFrame, on => viewMenu.ToggleHillFrameCS(on), ref top);
                AddLayer("Clouds", () => clouds, on => clouds = on, ref top);
            }

            AddLayer("Body axes", () => VizardGUISettings.AllSpacecraftCSOn, ShowBodyAxes, ref top);
            RectTransform hideRow = MissionTheme.Row("Hide", leftPanel, top + 10, 24, 1, 1);
            MissionTheme.Paint(MissionTheme.Row("Rule", hideRow, -4, 1), MissionTheme.Line);
            ClickRow.Create(MissionTheme.Fill("Row", hideRow), "Hide panels", () => SetPanelsHidden(true), false);
            leftPanel.offsetMin = new Vector2(Gap, -Gap - top - 38);
        }

        private void Section(string name, ref float top)
        {
            top += 7;
            MissionTheme.Paint(MissionTheme.Row("Rule", leftPanel, top, 1), MissionTheme.Line);
            MissionTheme.Heading(leftPanel, name, top + 8);
            top += 28;
        }

        private void More(string text, ref float top)
        {
            MissionTheme.Label(MissionTheme.Row("More", leftPanel, top, 20, 26, 8), text, 11, MissionTheme.Muted);
            top += 20;
        }

        /// <summary>Shows the ground stations once they are known, with the passes of the shown spacecraft.</summary>
        private void ShowStationRows()
        {
            if (stationRows.Count == 0 && history.Stations.Count > 0)
            {
                BuildLeftPanel();
            }

            foreach (KeyValuePair<GroundStation, ClickRow> row in stationRows)
            {
                int count = passes.FindAll(pass => pass.Station == row.Key).Count;
                row.Value.On = row.Key.On;
                row.Value.Note = row.Key.On && count > 0 ? count == 1 ? "1 pass" : count + " passes" : "";
            }
        }

        private void BuildViews()
        {
            center = MissionTheme.Fill("Center", root);
            groundView = new GroundView(MissionTheme.Fill("Ground view", center), SeekTo, value =>
            {
                mask = value;
                ShowTrack();
            });
            attitudeView = new AttitudeView(MissionTheme.Fill("Attitude view", center), SeekTo);
            deltaVView = new DeltaVView(MissionTheme.Fill("Delta-V view", center), SeekTo);
            orbitView = MissionTheme.Fill("Orbit view", center);
            frameSwitch = new ViewSwitch(orbitView, 0, new[] {"Inertial", "Earth-fixed", "Hill"}, new float[] {66, 86, 42},
                index => CameraFrame.Kind = (FrameKind) index);
            focusSwitch = new ViewSwitch(orbitView, 1, new[] {"Earth", "Spacecraft", "Free"}, new float[] {54, 84, 44}, Focus);
            inset = new MapInset(orbitView, () => ShowView(View.Ground));
        }

        private void Focus(int index)
        {
            if (track == null || !VizardGUISettings.AssetLoadingComplete)
            {
                return;
            }

            if (index == 2)
            {
                CameraFrame.SetFreeLook(!CameraFrame.FreeLook);
                Say(CameraFrame.FreeLook ? "Free: drag to look around from this place" : "Drag to move around the target");
                return;
            }

            CameraFrame.SetFreeLook(false);
            if (index == 0)
            {
                ShowPlanet();
            }
            else
            {
                LookAt(SpacecraftStateUtilities.SpacecraftList[track.MessageIndex]);
            }
        }

        /// <summary>
        /// Shows the central body with the whole orbit. The Sun stands to the side, so that day and night are seen, and the
        /// spacecraft is on the near side.
        /// </summary>
        private void ShowPlanet()
        {
            GameObject body = track.Body != null ? CelestialBodyStateUtilities.GetGameObjectWithBodyName(track.Body.Name) : null;
            if (body == null || body.CompareTag("Sun"))
            {
                return;
            }

            MainCameraViewManager manager = MainCameraUtilities.MainCamera.GetComponent<MainCameraViewManager>();
            manager.SetupChangeOfMainCameraTarget(body);
            OrbitState? state = RunHistory.StateIn(MessageList.CurrentMessage, track);
            float reach = 1.15f; // [planet radii] The largest distance of the orbit
            if (state.HasValue)
            {
                double high = state.Value.Bound ? state.Value.ApoapsisKm : state.Value.AltitudeKm;
                foreach (float altitude in track.AltitudeKm)
                {
                    high = float.IsNaN(altitude) ? high : Math.Max(high, altitude);
                }

                reach = Mathf.Clamp(1 + (float) (high * 1e3 / track.Body.Radius), 1.15f, 60);
            }

            Vector3 sun = SunLight.Direction;
            sun.y = 0;
            sun = sun.sqrMagnitude > 0.01f ? sun.normalized : Vector3.right;
            Vector3 craft = SunLight.ToUnity(track.Path[history.IndexAt(CurrentTime())].Meters);
            float side = Vector3.Dot(Vector3.Cross(sun, craft), Vector3.up) >= 0 ? 1 : -1;
            Vector3 from = Quaternion.AngleAxis(52 * side, Vector3.up) * sun;
            from = (from + Vector3.up * 0.42f).normalized;
            // The planet gets its size in the new view only with the next update
            float size = (float) (track.Body.Radius / CelestialBodyStateUtilities.LocalPlanetViewScale);
            float distance = Mathf.Max(3.3f, 2.7f * reach) * size;
            Transform rig = manager.cameraRigTransform;
            rig.position = from * distance; // The target is the origin
            rig.LookAt(Vector3.zero, Vector3.up);
            MainCameraUtilities.TrueCameraDistanceToTargetMeters = distance * CelestialBodyStateUtilities.GetCurrentScale();
            manager.SetOffset();
            manager.SetUp();
            manager.AdjustClippingPlanes(false);
            VizardGUISettings.UpdateAllLineRenderers();
        }

        /// <summary>Puts the camera on the side away from the Sun, so that the Sun is behind the target.</summary>
        private void FaceSun()
        {
            if (!SunLight.Known || !VizardGUISettings.AssetLoadingComplete)
            {
                return;
            }

            MainCameraViewManager manager = MainCameraUtilities.MainCamera.GetComponent<MainCameraViewManager>();
            Transform rig = manager.cameraRigTransform, target = MainCameraUtilities.CameraTarget.transform;
            float distance = (rig.position - target.position).magnitude;
            Vector3 aside = Vector3.Cross(SunLight.Direction, Vector3.up).normalized;
            float angle = MainCameraUtilities.CameraTargetIsSpacecraftOrEffector ? 14 : 24;
            rig.position = target.position + Quaternion.AngleAxis(-angle, aside) * -SunLight.Direction * distance;
            rig.LookAt(target, Vector3.up);
            CameraFrame.SetFreeLook(false);
            manager.SetOffset();
            manager.SetUp();
        }

        private void BuildTabs(Transform canvas)
        {
            Transform menuBar = canvas.Find("MenuBar");
            if (menuBar == null)
            {
                return;
            }

            string[] names = {"Orbit", "Ground", "Attitude", "Delta-V"};
            RectTransform bar = MissionTheme.Box("Views", menuBar, Vector2.zero, new Vector2(0, 1),
                new Vector2(VizardLook.MenuEnd, 0), new Vector2(VizardLook.MenuEnd + 68 * names.Length, 0));
            bar.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            for (int i = 0; i < names.Length; i++)
            {
                View target = (View) i;
                tabs[target] = ClickRow.Create(MissionTheme.Box(names[i], bar, new Vector2((float) i / names.Length, 0),
                    new Vector2((i + 1f) / names.Length, 1), Vector2.zero, Vector2.zero), names[i], () => ShowView(target), false)
                    .Center().Underlined();
            }

            RectTransform present = MissionTheme.Box("Present", menuBar, new Vector2(1, 0), Vector2.one, new Vector2(-104, 2),
                new Vector2(-8, -2));
            present.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            MissionTheme.Frame(present);
            ClickRow.Create(MissionTheme.Box("Row", present, Vector2.zero, Vector2.one, Vector2.one, -Vector2.one),
                "Presentation", () => presentation.Set(true), false).Center();
        }

        private void ShowView(View target)
        {
            view = target;
            groundView.Visible = view == View.Ground;
            attitudeView.Visible = view == View.Attitude;
            deltaVView.Visible = view == View.DeltaV;
            orbitView.gameObject.SetActive(view == View.Orbit);
            inset.Visible = view == View.Orbit;
            foreach (KeyValuePair<View, ClickRow> tab in tabs)
            {
                tab.Value.On = tab.Key == view;
            }
        }

        /// <summary>The picture that Vizard puts on the globe is also the map.</summary>
        private Texture Surface()
        {
            GameObject body = track.Body != null ? CelestialBodyStateUtilities.GetGameObjectWithBodyName(track.Body.Name) : null;
            PlanetController planet = body != null ? body.GetComponent<PlanetController>() : null;
            Renderer globe = planet != null && planet.planetModel != null
                ? planet.planetModel.GetComponentInChildren<Renderer>(true)
                : null;
            return globe != null && globe.sharedMaterial != null && globe.sharedMaterial.HasProperty("_MainTex")
                ? globe.sharedMaterial.mainTexture
                : null;
        }

        private int AddTargets(List<GameObject> items, int most, ref float top)
        {
            if (items == null)
            {
                return 0;
            }

            for (int i = 0; i < items.Count && i < most; i++)
            {
                GameObject item = items[i];
                // A spacecraft keeps the name that the script gave it
                string text = item.CompareTag("Spacecraft") ? item.name : MissionTheme.Capital(item.name);
                ClickRow row = ClickRow.Create(MissionTheme.Row(item.name, leftPanel, top, 22, 1, 1),
                    text, () => LookAt(item));
                targetRows.Add(new KeyValuePair<GameObject, ClickRow>(item, row));
                top += 22;
            }

            return Math.Max(0, items.Count - most);
        }

        private static void LookAt(GameObject target)
        {
            if (target != null && target != MainCameraUtilities.CameraTarget && VizardGUISettings.AssetLoadingComplete)
            {
                MainCameraViewManager manager = MainCameraUtilities.MainCamera.GetComponent<MainCameraViewManager>();
                manager.SetupChangeOfMainCameraTarget(target);
                if (target.CompareTag("Spacecraft"))
                {
                    // Close enough to see its parts
                    manager.cameraRigTransform.position *= 0.45f;
                    MainCameraUtilities.TrueCameraDistanceToTargetMeters *= 0.45;
                    manager.SetOffset();
                }
            }
        }

        private void AddLayer(string text, Func<bool> isOn, Action<bool> set, ref float top)
        {
            ClickRow row = ClickRow.Create(MissionTheme.Row(text, leftPanel, top, 22, 1, 1), text, () =>
            {
                if (VizardGUISettings.AssetLoadingComplete)
                {
                    set(!isOn());
                    nextRefresh = 0;
                }
            });
            layerRows.Add(new KeyValuePair<Func<bool>, ClickRow>(isOn, row));
            top += 22;
        }

        private static void ShowBodyAxes(bool on)
        {
            VizardGUISettings.AllSpacecraftCSOn = on;
            if (MainCameraUtilities.CameraTarget.CompareTag("Spacecraft"))
            {
                VizardGUISettings.CameraTargetCSOn = on;
            }

            SpacecraftStateUtilities.UpdateSpacecraftCSVisibility();
        }

        private void BuildRightPanel()
        {
            rightPanel = MissionTheme.Box("Orbit panel", root, Vector2.one, Vector2.one,
                new Vector2(-Gap - RightWidth, -Gap - RightHeight),
                new Vector2(-Gap, -Gap));
            MissionTheme.Frame(rightPanel);
            MissionTheme.Heading(rightPanel, "ORBITAL STATE", 10);
            craftName = MissionTheme.Label(MissionTheme.Row("Name", rightPanel, 27, 16, 12, 12), "", 12,
                MissionTheme.Text);

            altitudeText = BigNumber("Altitude, km", 0, 47);
            speedText = BigNumber("Speed, km/s", 0.5f, 47);
            latitudeText = BigNumber("Latitude", 0, 91);
            longitudeText = BigNumber("Longitude", 0.5f, 91);
            string[] names = {"Periapsis altitude", "Apoapsis altitude", "Eccentricity", "Inclination", "Period"};
            for (int i = 0; i < names.Length; i++)
            {
                float top = 140 + 18 * i;
                MissionTheme.Label(MissionTheme.Row(names[i], rightPanel, top, 18, 12, 110), names[i], 11,
                    MissionTheme.Muted);
                elementTexts[i] = MissionTheme.Label(MissionTheme.Row("Value", rightPanel, top, 18, 130, 12), "-", 11,
                    MissionTheme.Text, TextAlignmentOptions.MidlineRight, true);
            }

            altitudeChart = new ChartPanel(rightPanel, StateHeight, "ALTITUDE", "km", "0.0", MissionTheme.Altitude,
                SeekTo);
            speedChart = new ChartPanel(rightPanel, StateHeight + ChartPanel.Height, "SPEED", "km/s", "0.000",
                MissionTheme.Speed, SeekTo);
            RectTransform key = MissionTheme.Row("Key", rightPanel, StateHeight + 2 * ChartPanel.Height - 4, 18, 12, 12);
            MissionTheme.Paint(MissionTheme.Box("Eclipse", key, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -4),
                new Vector2(12, 4)), MissionTheme.Fade(MissionTheme.Eclipse, 0.45f));
            MissionTheme.Label(MissionTheme.Row("Name", key, 0, 18, 18), "Eclipse", 11, MissionTheme.Muted);
            MissionTheme.Paint(MissionTheme.Box("Burn", key, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(76, -6),
                new Vector2(78, 6)), MissionTheme.Burn);
            MissionTheme.Label(MissionTheme.Row("Name", key, 0, 18, 84), "Burn", 11, MissionTheme.Muted);
            burnTable = MissionTheme.Row("Burns", rightPanel, RightHeight, 10);
        }

        /// <summary>Short list of the burns under the charts, as far as the window has room for it.</summary>
        private void ShowBurnTable()
        {
            EventMarks.Clear(burnTable);
            float room = root.rect.height - EventTimeline.Height - 2 * Gap - RightHeight;
            int rows = Mathf.Min(track.Burns.Count, Mathf.FloorToInt((room - 62) / 18));
            float height = 0;
            if (rows > 0)
            {
                MissionTheme.Paint(MissionTheme.Row("Rule", burnTable, 0, 1), MissionTheme.Line);
                MissionTheme.Heading(burnTable, "DELTA-V", 7);
                BurnRow(5, "", "Start", "m/s", "kg", MissionTheme.Muted);
                double speed = 0, propellant = 0;
                foreach (BurnEvent burn in track.Burns)
                {
                    speed += burn.DeltaV;
                    propellant += burn.PropellantKg;
                }

                for (int i = 0; i < rows; i++)
                {
                    BurnEvent burn = track.Burns[i];
                    BurnRow(24 + 18 * i, burn.Name, MissionTheme.Clock(burn.Start), MissionTheme.Number(burn.DeltaV, "0.0"),
                        MissionTheme.Number(burn.PropellantKg, "0.0"), MissionTheme.Text);
                }

                height = 24 + 18 * rows;
                MissionTheme.Paint(MissionTheme.Row("Rule", burnTable, height + 1, 1, 12, 12), MissionTheme.Line);
                string rest = track.Burns.Count > rows ? $"All {track.Burns.Count}" : "Total";
                BurnRow(height + 3, rest, "", MissionTheme.Number(speed, "0.0"), MissionTheme.Number(propellant, "0.0"),
                    MissionTheme.Text);
                height += 26;
            }

            rightPanel.offsetMin = new Vector2(-Gap - RightWidth, -Gap - RightHeight - height);
        }

        private void BurnRow(float top, string name, string start, string speed, string propellant, Color color)
        {
            RectTransform row = MissionTheme.Row("Burn", burnTable, top, 18, 12, 12);
            MissionTheme.Label(MissionTheme.Row("Name", row, 0, 18, 0, 160), name, 11, color);
            float[] edges = {74, 150, 202, RightWidth - 24};
            string[] cells = {start, speed, propellant};
            for (int i = 0; i < cells.Length; i++)
            {
                MissionTheme.Label(MissionTheme.Box("Cell", row, Vector2.zero, new Vector2(0, 1), new Vector2(edges[i], 0),
                    new Vector2(edges[i + 1], 0)), cells[i], 11, color, TextAlignmentOptions.MidlineRight);
            }
        }

        private TextMeshProUGUI BigNumber(string name, float left, float top)
        {
            RectTransform cell = MissionTheme.Box(name, rightPanel, new Vector2(left, 1), new Vector2(left + 0.5f, 1),
                new Vector2(12, -top - 44), new Vector2(-4, -top));
            MissionTheme.Label(MissionTheme.Row("Name", cell, 0, 15), name, 10, MissionTheme.Muted);
            return MissionTheme.Label(MissionTheme.Row("Value", cell, 14, 28), "-", 20, MissionTheme.Text,
                TextAlignmentOptions.MidlineLeft, true);
        }

        private void BuildShowButton()
        {
            showButton = MissionTheme.Box("Show", root, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(Gap, -Gap - 24), new Vector2(Gap + 104, -Gap));
            MissionTheme.Frame(showButton);
            ClickRow.Create(MissionTheme.Box("Row", showButton, Vector2.zero, Vector2.one, Vector2.one, -Vector2.one),
                "Show panels", () => SetPanelsHidden(false), false);
        }

        /// <summary>Hides the side panels. The timeline stays, because it is the time control.</summary>
        private void SetPanelsHidden(bool hidden)
        {
            panelsHidden = hidden;
            leftPanel.gameObject.SetActive(!hidden);
            rightPanel.gameObject.SetActive(!hidden);
            showButton.gameObject.SetActive(hidden);
            center.offsetMin = new Vector2(hidden ? Gap : 2 * Gap + LeftWidth, EventTimeline.Height + Gap);
            center.offsetMax = new Vector2(hidden ? -Gap : -2 * Gap - RightWidth, hidden ? -2 * Gap - 24 : -Gap);
        }

    }
}
