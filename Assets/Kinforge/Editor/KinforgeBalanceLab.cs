using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kinforge.Sim;
using UnityEditor;
using UnityEngine;

namespace Kinforge.EditorTools
{
    /// <summary>
    /// Kinforge > Balance Lab: change balance knobs, run raids, camp fights or whole bot campaigns headlessly
    /// over many seeds, and compare against the defaults on the same seeds. Changed knobs are remembered
    /// (EditorPrefs) and, unless turned off, also apply when you press Play.
    /// </summary>
    public sealed class KinforgeBalanceLab : EditorWindow
    {
        private sealed class Entry
        {
            public string Title, Text, When;
            public LabResult A, B;               // A/B (A null for a single run)
            public Knob SweepKnob;
            public List<float> SweepValues;
            public List<LabResult> Sweep;
        }

        private LabSetup _setup = new LabSetup();
        private Vector2 _knobScroll, _resultScroll;
        private string _filter = "";
        private readonly HashSet<string> _open = new HashSet<string>();
        private bool _setupOpen = true, _onlyChanged;
        private int _sweepKnob;
        private string _sweepValues = "";
        private readonly List<Entry> _history = new List<Entry>();
        private int _shown;

        // Background run
        private Task _task;
        private volatile bool _stop;
        private int _done, _total;
        private Entry _pending;
        private string _error;
        private double _startedAt;

        private GUIStyle _bold, _small, _good, _bad;
        private string _bannerWhileRunning;

        [MenuItem("Kinforge/Balance Lab")]
        public static void Open()
        {
            var w = GetWindow<KinforgeBalanceLab>("Balance Lab");
            w.minSize = new Vector2(560f, 420f);
        }

        private void OnEnable()
        {
            BalanceOverrides.Apply();
            string json = EditorPrefs.GetString(BalanceOverrides.SetupKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { JsonUtility.FromJsonOverwrite(json, _setup); }
                catch (Exception) { _setup = new LabSetup(); }
            }
            if (_setup.Paths == null) _setup.Paths = new PathId[0];
            if (_open.Count == 0 && Tuning.Groups.Count > 0) _open.Add(Tuning.Groups[0]);
            EditorApplication.update += Tick;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            _stop = true;
        }

        private void Tick()
        {
            if (_task == null) return;
            if (_task.IsCompleted) Finish();
            Repaint();
        }

        private bool Running => _task != null && !_task.IsCompleted;

        private void Styles()
        {
            if (_bold != null) return;
            _bold = new GUIStyle(EditorStyles.label) { fontStyle = FontStyle.Bold };
            _small = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
            _good = new GUIStyle(EditorStyles.label) { normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.45f, 0.85f, 0.45f) : new Color(0.1f, 0.5f, 0.1f) } };
            _bad = new GUIStyle(EditorStyles.label) { normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.95f, 0.45f, 0.4f) : new Color(0.7f, 0.1f, 0.1f) } };
        }

        private void OnGUI()
        {
            Styles();
            Toolbar();
            EditorGUILayout.BeginHorizontal();
            float left = Mathf.Max(300f, position.width * 0.46f);
            EditorGUILayout.BeginVertical(GUILayout.Width(left));
            bool locked = Running || (EditorApplication.isPlaying && !BalanceOverrides.UseInPlayMode);
            using (new EditorGUI.DisabledScope(locked)) Knobs();
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical();
            using (new EditorGUI.DisabledScope(Running)) Setup();
            Results();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        // --- Toolbar ---------------------------------------------------------------------------

        private void Toolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            using (new EditorGUI.DisabledScope(Running))
            {
                if (GUILayout.Button("Load preset", EditorStyles.toolbarButton, GUILayout.Width(80f))) LoadPreset();
                if (GUILayout.Button("Save preset", EditorStyles.toolbarButton, GUILayout.Width(80f))) SavePreset();
                using (new EditorGUI.DisabledScope(Tuning.ChangedCount == 0))
                {
                    if (GUILayout.Button("Reset all", EditorStyles.toolbarButton, GUILayout.Width(70f)) &&
                        EditorUtility.DisplayDialog("Reset all knobs", "Put every balance knob back to its default?", "Reset", "Cancel"))
                    {
                        Tuning.ResetAll();
                        BalanceOverrides.Save();
                    }
                }
            }
            GUILayout.FlexibleSpace();
            bool use = BalanceOverrides.UseInPlayMode;
            bool now = GUILayout.Toggle(use, new GUIContent("Use in Play mode", "Changed knobs also apply when you press Play (never in builds)."), EditorStyles.toolbarButton, GUILayout.Width(110f));
            if (now != use) BalanceOverrides.UseInPlayMode = now;
            EditorGUILayout.EndHorizontal();

            if (Running)
            {
                // A comparison swaps every knob to its default for its first half; show what was set when it started.
                EditorGUILayout.HelpBox(_bannerWhileRunning, MessageType.Info);
                return;
            }
            int changed = Tuning.ChangedCount;
            string msg = changed == 0
                ? "All knobs at their defaults."
                : $"{changed} knob{(changed == 1 ? "" : "s")} changed: {Tuning.Describe()}." +
                  (BalanceOverrides.UseInPlayMode ? " They also apply in Play mode." : " Play mode uses the defaults.");
            EditorGUILayout.HelpBox(msg, changed == 0 ? MessageType.None : MessageType.Info);
        }

        // --- Knobs -----------------------------------------------------------------------------

        private void Knobs()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Find", "Filter knobs by name, group or description."), GUILayout.Width(32f));
            _filter = EditorGUILayout.TextField(_filter);
            _onlyChanged = GUILayout.Toggle(_onlyChanged, "Changed only", EditorStyles.miniButton, GUILayout.Width(90f));
            EditorGUILayout.EndHorizontal();
            _knobScroll = EditorGUILayout.BeginScrollView(_knobScroll);
            bool filtering = !string.IsNullOrEmpty(_filter) || _onlyChanged;
            foreach (var g in Tuning.Groups)
            {
                var knobs = Tuning.All.Where(k => k.Group == g && Matches(k)).ToList();
                if (knobs.Count == 0) continue;
                int ch = knobs.Count(k => k.Changed);
                bool open = filtering || _open.Contains(g);
                bool now = EditorGUILayout.Foldout(open, ch > 0 ? $"{g}  ({ch} changed)" : g, true);
                if (!filtering && now != open) { if (now) _open.Add(g); else _open.Remove(g); }
                if (!now) continue;
                EditorGUI.indentLevel++;
                foreach (var k in knobs) KnobRow(k);
                EditorGUI.indentLevel--;
                EditorGUILayout.Space();
            }
            EditorGUILayout.EndScrollView();
        }

        private bool Matches(Knob k)
        {
            if (_onlyChanged && !k.Changed) return false;
            if (string.IsNullOrEmpty(_filter)) return true;
            string f = _filter.Trim();
            return k.Name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0 || k.Id.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   k.Help.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0 || k.Group.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void KnobRow(Knob k)
        {
            EditorGUILayout.BeginHorizontal();
            var label = new GUIContent(k.Name, $"{k.Help}\nBalance.{k.Id}, default {k.Show(k.Default)}");
            float v = k.Value;
            float nv;
            EditorGUI.BeginChangeCheck();
            if (k.Integer) nv = EditorGUILayout.IntSlider(label, Mathf.RoundToInt(v), Mathf.RoundToInt(k.Min), Mathf.RoundToInt(Mathf.Max(k.Max, v)));
            else nv = EditorGUILayout.Slider(label, v, Mathf.Min(k.Min, v), Mathf.Max(k.Max, v));
            if (EditorGUI.EndChangeCheck())
            {
                Tuning.Set(k.Id, nv);
                BalanceOverrides.Save();
            }
            GUILayout.Label(k.Show(k.Value), k.Changed ? _bold : EditorStyles.label, GUILayout.Width(52f));
            using (new EditorGUI.DisabledScope(!k.Changed))
            {
                if (GUILayout.Button(new GUIContent("R", $"Reset to {k.Show(k.Default)}"), EditorStyles.miniButton, GUILayout.Width(22f)))
                {
                    Tuning.Set(k.Id, k.Default);
                    BalanceOverrides.Save();
                    GUI.FocusControl(null);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        // --- Setup -----------------------------------------------------------------------------

        private void Setup()
        {
            EditorGUI.BeginChangeCheck();
            var s = _setup;
            _setupOpen = EditorGUILayout.Foldout(_setupOpen, "Test", true);
            if (_setupOpen)
            {
                EditorGUI.indentLevel++;
                var test = (LabTest)EditorGUILayout.EnumPopup(new GUIContent("Test", "Raid: one kin-band vs Rustmaw on the flat arena. Camp: one camp fight. Campaign: the scripted player plays a whole world."), s.Test);
                if (test != s.Test)
                {
                    s.Test = test;
                    if (test == LabTest.Campaign) { s.Runs = Mathf.Min(s.Runs, 12); }
                }
                s.Runs = EditorGUILayout.IntSlider(new GUIContent("Seeds", "More seeds = smaller error bars, longer runs."), s.Runs, 4, s.Test == LabTest.Campaign ? 40 : 200);
                s.FirstSeed = EditorGUILayout.IntField(new GUIContent("First seed", "Run i uses seed first + i; both A/B columns use the same seeds."), s.FirstSeed);
                if (s.Test != LabTest.Campaign)
                {
                    s.Level = EditorGUILayout.IntSlider(new GUIContent("Field level", "Every Vhorn's level; paths are trained as far as it allows."), s.Level, 1, Balance.MaxLevel);
                    s.Gear = EditorGUILayout.IntPopup(new GUIContent("Gear", "Plain gear of one tier in every slot."), s.Gear, new[] { new GUIContent("Scrap"), new GUIContent("Ferrite"), new GUIContent("Alloy") }, new[] { 1, 2, 3 });
                    s.Doctrine = EditorGUILayout.IntSlider(new GUIContent("Doctrine tier", "How seasoned the band is with its strategies (0-3)."), s.Doctrine, 0, 3);
                }
                s.Titan = EditorGUILayout.Toggle(new GUIContent("Titan Form"), s.Titan);
                if (s.Test == LabTest.Raid)
                {
                    s.PhaseCommander = EditorGUILayout.Toggle(new GUIContent("Phase commander", "A scripted commander switches strategy with Rustmaw's phases; off holds Defensive Formation."), s.PhaseCommander);
                }
                else if (s.Test == LabTest.Camp)
                {
                    s.Camp = EditorGUILayout.Popup("Camp", s.Camp, BalanceLab.CampNames);
                    s.CampTier = EditorGUILayout.IntSlider(new GUIContent("Camp tier", "Deeper camps: more health and damage per tier."), s.CampTier, 1, 4);
                    s.Stance = (CommandType)EditorGUILayout.EnumPopup("Strategy", s.Stance);
                }
                else
                {
                    s.CampaignMinutes = EditorGUILayout.IntSlider(new GUIContent("Time limit (min)"), s.CampaignMinutes, 30, 180);
                    s.ReadyLevel = EditorGUILayout.IntSlider(new GUIContent("Raids at level", "Lowest field level before the bot raids."), s.ReadyLevel, 3, Balance.MaxLevel);
                    s.WipeEndsRun = EditorGUILayout.Toggle(new GUIContent("A wipe ends the run", "The game's rule. Off: a wiped band recovers at the Kin Cradle, as it used to."), s.WipeEndsRun);
                }
                Paths(s);
                EditorGUI.indentLevel--;
            }
            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(BalanceOverrides.SetupKey, JsonUtility.ToJson(_setup));

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (Running)
            {
                var r = EditorGUILayout.GetControlRect(GUILayout.Height(20f));
                float p = _total > 0 ? Mathf.Clamp01(_done / (float)_total) : 0f;
                EditorGUI.ProgressBar(r, p, $"{_done}/{_total} runs  ({EditorApplication.timeSinceStartup - _startedAt:0} s)");
                if (GUILayout.Button("Stop", GUILayout.Width(60f), GUILayout.Height(20f))) _stop = true;
            }
            else
            {
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(new GUIContent(Tuning.ChangedCount > 0 ? "Compare with defaults" : "Run",
                            "Runs the test with every knob at its default and again with your changes, on the same seeds."), GUILayout.Height(24f)))
                        Start(Tuning.ChangedCount > 0);
                    using (new EditorGUI.DisabledScope(Tuning.ChangedCount == 0))
                        if (GUILayout.Button(new GUIContent("Tuned only", "Skip the defaults run."), GUILayout.Width(80f), GUILayout.Height(24f))) Start(false);
                }
            }
            EditorGUILayout.EndHorizontal();
            if (EditorApplication.isPlaying) EditorGUILayout.HelpBox("Leave Play mode to run the lab (it runs its own worlds).", MessageType.None);

            using (new EditorGUI.DisabledScope(Running || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.BeginHorizontal();
                var names = Tuning.All.Select(k => $"{k.Group}/{k.Name}").ToArray();
                _sweepKnob = Mathf.Clamp(_sweepKnob, 0, names.Length - 1);
                int was = _sweepKnob;
                _sweepKnob = EditorGUILayout.Popup(_sweepKnob, names);
                var knob = Tuning.All[_sweepKnob];
                if (was != _sweepKnob || string.IsNullOrEmpty(_sweepValues)) _sweepValues = SuggestSweep(knob);
                _sweepValues = EditorGUILayout.TextField(_sweepValues);
                if (GUILayout.Button(new GUIContent("Sweep", "Runs the test once per value of this knob (other changes stay)."), GUILayout.Width(60f))) StartSweep(knob);
                EditorGUILayout.EndHorizontal();
            }
        }

        private static string SuggestSweep(Knob k)
        {
            float d = k.Default;
            var vals = d == 0f ? new[] { 0f, k.Max * 0.25f, k.Max * 0.5f, k.Max } : new[] { d * 0.5f, d * 0.75f, d, d * 1.25f, d * 1.5f };
            return string.Join(", ", vals.Select(v => k.Integer ? Mathf.Round(v).ToString() : v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Distinct());
        }

        private void Paths(LabSetup s)
        {
            EditorGUILayout.LabelField("Paths", EditorStyles.boldLabel);
            var chosen = new List<PathId>();
            for (int i = 0; i < LabSetup.Classes.Length; i++)
            {
                var role = LabSetup.Classes[i];
                var options = ClassDefs.Paths(role);
                if (options.Length == 0) continue;
                var cur = s.PathFor(role);
                int idx = Math.Max(0, Array.FindIndex(options, p => p.Id == cur));
                string cls = UnitDefs.Get(UnitDefs.SquadRoles[PlayerUnits.RoleIndex(role)]).Name;
                idx = EditorGUILayout.Popup(cls, idx, options.Select(p => p.Name + (p.Id == PlayerUnits.DefaultPath(role) ? " (default)" : "")).ToArray());
                chosen.Add(options[idx].Id);
            }
            s.Paths = chosen.ToArray();
            var bonds = ClassDefs.Bonds.Where(b => chosen.Contains(b.A) && chosen.Contains(b.B)).Select(b => b.Name).ToList();
            EditorGUILayout.LabelField("Bonds", bonds.Count == 0 ? "none" : string.Join(", ", bonds), _small);
        }

        // --- Running ---------------------------------------------------------------------------

        private void Start(bool compare)
        {
            var setup = _setup.Clone();
            var entry = new Entry { Title = setup.Describe(), When = DateTime.Now.ToString("HH:mm") };
            Launch(entry, compare ? setup.Runs * 2 : setup.Runs, () =>
            {
                if (compare)
                {
                    var (a, b) = BalanceLab.Compare(setup, OnProgress, () => _stop);
                    entry.A = a;
                    entry.B = b;
                    entry.Text = BalanceLab.CompareTable(a, b);
                }
                else
                {
                    entry.B = BalanceLab.Run(setup, OnProgress, () => _stop);
                    entry.Text = entry.B.Summary() + $"  (win rate ±{entry.B.WinMargin * 100f:0} points at 95% over {entry.B.Count} seeds)\n";
                }
            });
        }

        private void StartSweep(Knob knob)
        {
            var values = new List<float>();
            foreach (var part in _sweepValues.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (float.TryParse(part, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) values.Add(v);
            }
            if (values.Count == 0) { _error = "Sweep values: a comma-separated list of numbers, e.g. 1, 1.5, 2"; return; }
            var setup = _setup.Clone();
            var entry = new Entry { Title = $"Sweep {knob.Name}: {setup.Describe()}", When = DateTime.Now.ToString("HH:mm"), SweepKnob = knob, SweepValues = values };
            Launch(entry, setup.Runs * values.Count, () =>
            {
                entry.Sweep = BalanceLab.Sweep(setup, knob, values, OnProgress, () => _stop);
                entry.Text = SweepText(entry);
            });
        }

        private void Launch(Entry entry, int total, Action work)
        {
            _stop = false;
            _done = 0;
            _total = total;
            _error = null;
            _pending = entry;
            _startedAt = EditorApplication.timeSinceStartup;
            _bannerWhileRunning = $"Running with: {Tuning.Describe()}. Knobs are locked until it finishes.";
            // A script reload mid-run would tear the worlds down under the worker threads.
            EditorApplication.LockReloadAssemblies();
            _task = Task.Run(work);
        }

        private void OnProgress(int done, int total)
        {
            Interlocked.Exchange(ref _done, done);
            Interlocked.Exchange(ref _total, total);
        }

        private void Finish()
        {
            var t = _task;
            _task = null;
            EditorApplication.UnlockReloadAssemblies();
            BalanceOverrides.Apply(); // in case a sweep or compare was interrupted mid-swap
            if (t.IsFaulted)
            {
                _error = t.Exception?.GetBaseException().Message;
                Debug.LogException(t.Exception?.GetBaseException());
                return;
            }
            if (_pending.Text == null) return;
            if (_stop) _pending.Title = "(stopped early) " + _pending.Title;
            _history.Insert(0, _pending);
            if (_history.Count > 20) _history.RemoveAt(_history.Count - 1);
            _shown = 0;
            Debug.Log("[Balance Lab] " + _pending.Text);
            _pending = null;
        }

        // --- Results ---------------------------------------------------------------------------

        private void Results()
        {
            EditorGUILayout.Space();
            if (_error != null) EditorGUILayout.HelpBox(_error, MessageType.Error);
            if (_history.Count == 0)
            {
                EditorGUILayout.HelpBox("Change knobs on the left, pick a test, then Compare with defaults. Both columns run on the same seeds, " +
                                        "so differences come from your changes. Win rates are ± the margin shown (more seeds shrink it).", MessageType.None);
                return;
            }
            EditorGUILayout.BeginHorizontal();
            _shown = Mathf.Clamp(_shown, 0, _history.Count - 1);
            _shown = EditorGUILayout.Popup(_shown, _history.Select((h, i) => $"{h.When}  {Trim(h.Title, 70)}").ToArray());
            var e = _history[_shown];
            if (GUILayout.Button(new GUIContent("Copy", "Copy this result as text."), GUILayout.Width(50f))) EditorGUIUtility.systemCopyBuffer = e.Text;
            if (GUILayout.Button(new GUIContent("Clear", "Forget all results."), GUILayout.Width(50f))) { _history.Clear(); return; }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField(e.Title, _small);
            _resultScroll = EditorGUILayout.BeginScrollView(_resultScroll);
            if (e.Sweep != null) SweepTable(e);
            else Table(e);
            EditorGUILayout.EndScrollView();
        }

        private static string Trim(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        private void Table(Entry e)
        {
            var b = e.B;
            EditorGUILayout.LabelField("Tuning: " + b.Tuning, _small);
            Row("", e.A != null ? "defaults" : "", "tuned", e.A != null ? "change" : "", _bold, _bold);
            foreach (var m in b.Metrics)
            {
                float vb = m.Get(b);
                if (e.A == null) { Row(m.Name, "", m.Show(vb), "", EditorStyles.label, EditorStyles.label); continue; }
                float va = m.Get(e.A);
                int verdict = BalanceLab.Verdict(m, va, vb);
                Row(m.Name, m.Show(va), m.Show(vb), BalanceLab.Delta(m, va, vb), EditorStyles.label, verdict > 0 ? _good : verdict < 0 ? _bad : EditorStyles.label);
            }
            EditorGUILayout.LabelField($"Win rate ±{b.WinMargin * 100f:0} points at 95% over {b.Count} seeds · {b.WallSeconds:0.0} s" +
                                       (b.Stopped ? " · stopped early" : ""), _small);
            EditorGUILayout.LabelField("Green: better for the player; red: worse. Neutral rows (times, counts) stay white.", _small);
        }

        private void Row(string name, string a, string b, string d, GUIStyle valueStyle, GUIStyle deltaStyle)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(190f));
            GUILayout.Label(a, valueStyle, GUILayout.Width(70f));
            GUILayout.Label(b, valueStyle, GUILayout.Width(70f));
            GUILayout.Label(d, deltaStyle, GUILayout.Width(80f));
            EditorGUILayout.EndHorizontal();
        }

        private void SweepTable(Entry e)
        {
            EditorGUILayout.LabelField("Other changes: " + (e.Sweep.Count > 0 ? e.Sweep[0].Tuning : ""), _small);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(e.SweepKnob.Name, _bold, GUILayout.Width(190f));
            for (int i = 0; i < e.Sweep.Count; i++)
                GUILayout.Label(e.SweepKnob.Show(e.SweepValues[i]) + (Mathf.Abs(e.SweepValues[i] - e.SweepKnob.Default) < 1e-5f ? "*" : ""), _bold, GUILayout.Width(62f));
            EditorGUILayout.EndHorizontal();
            foreach (var m in BalanceLab.MetricsFor(e.Sweep[0].Setup.Test))
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(m.Name, GUILayout.Width(190f));
                foreach (var r in e.Sweep) GUILayout.Label(m.Show(m.Get(r)), GUILayout.Width(62f));
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField($"* = default · {e.Sweep[0].Count} seeds per value", _small);
        }

        private static string SweepText(Entry e)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(e.Title).Append('\n');
            sb.Append($"  {e.SweepKnob.Id,-30}");
            foreach (float v in e.SweepValues) sb.Append($" {e.SweepKnob.Show(v),9}");
            sb.Append('\n');
            if (e.Sweep.Count == 0) return sb.ToString();
            foreach (var m in BalanceLab.MetricsFor(e.Sweep[0].Setup.Test))
            {
                sb.Append($"  {m.Name,-30}");
                foreach (var r in e.Sweep) sb.Append($" {m.Show(m.Get(r)),9}");
                sb.Append('\n');
            }
            return sb.ToString();
        }

        // --- Presets ---------------------------------------------------------------------------

        private static string PresetFolder
        {
            get
            {
                string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "BalancePresets");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private void SavePreset()
        {
            string path = EditorUtility.SaveFilePanel("Save balance preset", PresetFolder, "preset.txt", "txt");
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, Tuning.Save());
        }

        private void LoadPreset()
        {
            string path = EditorUtility.OpenFilePanel("Load balance preset", PresetFolder, "txt");
            if (string.IsNullOrEmpty(path)) return;
            var errors = new List<string>();
            int n = Tuning.Load(File.ReadAllText(path), errors, resetFirst: true);
            BalanceOverrides.Save();
            _error = errors.Count > 0 ? $"Loaded {n} knob(s); {errors.Count} problem(s):\n" + string.Join("\n", errors) : null;
        }
    }

    /// <summary>
    /// Keeps Balance Lab changes across script reloads and editor restarts (EditorPrefs), and applies them
    /// to Play mode unless "Use in Play mode" is off. Builds never see them.
    /// </summary>
    [InitializeOnLoad]
    public static class BalanceOverrides
    {
        private const string Key = "Kinforge.BalanceLab.Overrides";
        private const string PlayKey = "Kinforge.BalanceLab.UseInPlayMode";
        public const string SetupKey = "Kinforge.BalanceLab.Setup";

        static BalanceOverrides()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode && !UseInPlayMode) Tuning.ResetAll();
            else Apply();
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        public static bool UseInPlayMode
        {
            get => EditorPrefs.GetBool(PlayKey, true);
            set => EditorPrefs.SetBool(PlayKey, value);
        }

        /// <summary>Applies the saved changes (every other knob at its default).</summary>
        public static void Apply()
        {
            string text = EditorPrefs.GetString(Key, "");
            var errors = new List<string>();
            Tuning.Load(text, errors, resetFirst: true);
            foreach (var e in errors) Debug.LogWarning("[Balance Lab] saved knob ignored: " + e);
        }

        public static void Save() => EditorPrefs.SetString(Key, Tuning.Save());

        private static void OnPlayMode(PlayModeStateChange s)
        {
            // Covers "Enter Play Mode Options" with domain reload off, where statics survive the switch.
            if (s == PlayModeStateChange.ExitingEditMode && !UseInPlayMode) Tuning.ResetAll();
            else if (s == PlayModeStateChange.EnteredEditMode) Apply();
        }
    }
}
