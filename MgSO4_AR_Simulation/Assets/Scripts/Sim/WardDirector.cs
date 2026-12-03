#if MGSO4_READY
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>
    /// What the scenario does in the 3D ward: taps on bedside items (Tap steps and free assessments), the
    /// item actions (reflex, syringe, pump, oxygen ...), the step events (seizure, time skip, reset), the
    /// brief seizure, the camera move of each step and "Replay step". Owns the bedside state that the
    /// scenario changes: assessments done, pump rate, syringe fill. Coroutines run on the controller.
    /// </summary>
    public class WardDirector
    {
        readonly ARSimController sim;
        readonly Ward ward;
        readonly VitalsMonitor monitor;
        readonly ScenarioRunner run;

        readonly HashSet<string> assessed = new HashSet<string>();
        float pumpRate;
        bool pumpRunning;
        float syringeFill;
        Vitals stepFromVitals;
        bool hasFromVitals;
        Coroutine replayCo;
        float nextSeizureBuzz;
        bool scenarioSeizing;      // seizure state of the scenario while the explorer is open

        static float Pace => ARSimController.Pace;

        public WardDirector(ARSimController sim, Ward ward, VitalsMonitor monitor, ScenarioRunner run)
        {
            this.sim = sim;
            this.ward = ward;
            this.monitor = monitor;
            this.run = run;
        }

        /// <summary>Assessments done since the last reset ("knee", "chest", "urine", "monitor").</summary>
        public HashSet<string> Assessed => assessed;
        public float PumpRate { get => pumpRate; set => pumpRate = value; }
        public bool PumpRunning { get => pumpRunning; set => pumpRunning = value; }

        /// <summary>Shows the pump rate and run state on the 3D pump.</summary>
        public void ShowPump() => ward.SetPump(pumpRate, pumpRunning);

        /// <summary>Display name of a bedside item (its id when unknown).</summary>
        public string ItemName(string id) => ward.Items.TryGetValue(id, out var it) ? L10n.T(it.DisplayName) : id;

        /// <summary>Leaving the current step: the replay and the brief seizure stop.</summary>
        public void LeaveStep()
        {
            if (replayCo != null) { sim.StopCoroutine(replayCo); replayCo = null; }
            StopBriefSeizure();
        }

        /// <summary>Entering step i: vitals, step event and camera move.</summary>
        public void EnterStep(int i, ScenarioStep step)
        {
            stepFromVitals = monitor.Current; hasFromVitals = i > 0;
            if (step.Vitals.HasValue) monitor.SetTarget(step.Vitals.Value, i == 0);
            ApplyEvent(step.OnEnter);
            FocusCamera(step);
        }

        /// <summary>Scenario tab to Toxicity explorer: keeps the scenario's seizure state for the way back.</summary>
        public void PauseForExplorer()
        {
            LeaveStep();
            scenarioSeizing = ward.Seizing;
        }

        /// <summary>Toxicity explorer back to the scenario tab.</summary>
        public void ResumeFromExplorer(bool debriefSaved) => ward.Seizing = scenarioSeizing && !debriefSaved;

        /// <summary>Phone buzz during a seizure (every frame).</summary>
        public void UpdateSeizureHaptics()
        {
            if (ward.Seizing && Time.time > nextSeizureBuzz) { Haptics.Seizure(); nextSeizureBuzz = Time.time + 1.6f; }
        }

        // ------------------------------------------------------------------ taps
        /// <summary>A tap on a 3D item. onScenarioTab: the Clinical scenario tab is open.</summary>
        public void OnItemTapped(string id, bool onScenarioTab)
        {
            Haptics.Click();
            var step = onScenarioTab ? run.Current : null;
            bool isTapStep = step != null && step.Kind == StepKind.Tap && !run.StepDone;
            var tapped = run.Tapped;

            if (isTapStep && step.Targets.Contains(id))
            {
                if (tapped.Contains(id)) return;
                if (step.Ordered)
                {
                    var next = step.Targets.First(t => !tapped.Contains(t));
                    if (next != id)
                    {
                        run.CountMiss();
                        sim.Toast(string.Format(L10n.T("Not yet. Follow the checklist order. Next: {0}"), ItemName(next)), 3f);
                        return;
                    }
                }
                tapped.Add(id);
                PerformAction(id, step);
                sim.Sheet.UpdateTapChecklist(step);
                if (step.Targets.All(t => tapped.Contains(t))) sim.StartCoroutine(CompleteTapStep(step));
                return;
            }

            // free exploration: assessments always allowed
            switch (id)
            {
                case "knee":
                case "chest":
                case "urine":
                case "monitor":
                    PerformAction(id, step);
                    break;
                default:
                    if (ward.Items.ContainsKey(id))
                        sim.Toast(isTapStep ? string.Format(L10n.T("{0} is not needed for this step."), ItemName(id)) : ItemName(id));
                    if (isTapStep) run.CountMiss();
                    break;
            }
        }

        void PerformAction(string id, ScenarioStep step)
        {
            var v = monitor.Target;
            var ci = CultureInfo.InvariantCulture;
            switch (id)
            {
                case "knee":
                    ward.Kick(v.reflex);
                    assessed.Add("knee");
                    sim.Toast(string.Format(L10n.T("Patellar reflex: {0}"), L10n.T(Vitals.ReflexText(v.reflex))), 3f);
                    break;
                case "chest":
                    assessed.Add("chest");
                    sim.Toast(string.Format(L10n.T("Respirations counted for 1 minute: {0}/min"), v.rr.ToString("0", ci)), 3f);
                    break;
                case "urine":
                    assessed.Add("urine");
                    sim.Toast(string.Format(L10n.T("Urine output in the last hour: {0} mL"), v.urine.ToString("0", ci)), 3f);
                    break;
                case "monitor":
                    assessed.Add("monitor");
                    sim.Toast(string.Format(L10n.T("Monitor: HR {0}, BP {1}/{2}, SpO2 {3}%"), v.hr.ToString("0", ci), v.sys.ToString("0", ci), v.dia.ToString("0", ci), v.spo2.ToString("0", ci)), 3f);
                    break;
                case "water":
                    syringeFill = 12f / 20f; ward.SetSyringeFill(syringeFill);
                    sim.Toast("You drew 12 mL of sterile water into the 20 mL syringe.");
                    break;
                case "mgso4":
                    if (step != null && step.Id == "S10") { syringeFill = 10f / 20f; sim.Toast("You drew 10 mL of MgSO4 50% (5 g)."); }
                    else { syringeFill = 1f; sim.Toast("You added 8 mL of MgSO4 50%. The syringe now holds 20 mL of 20% (4 g)."); }
                    ward.SetSyringeFill(syringeFill);
                    break;
                case "lignocaine":
                    syringeFill = 11f / 20f; ward.SetSyringeFill(syringeFill);
                    sim.Toast("You added 1 mL of lignocaine 2% to the 5 g of MgSO4.");
                    break;
                case "syringe":
                    sim.Toast("Syringe labelled: MgSO4 4 g in 20 mL (20%).");
                    break;
                case "pump":
                    pumpRunning = false;
                    ward.SetPump(pumpRate, false);
                    sim.Toast("Infusion stopped.");
                    break;
                case "o2":
                    ward.SetOxygen(true);
                    var t = monitor.Target; t.spo2 = Mathf.Max(t.spo2, 94f); monitor.SetTarget(t);
                    sim.Toast("Oxygen is on by face mask.");
                    break;
                case "cagluc":
                    sim.Toast("Calcium gluconate 10%, 10 mL (1 g), is drawn up.");
                    break;
                case "hammer":
                    sim.Toast("Reflex hammer. Tap the knee to test the patellar reflex.");
                    break;
            }
        }

        IEnumerator CompleteTapStep(ScenarioStep step)
        {
            run.MarkStepDone();
            ward.Highlight(null);
            yield return new WaitForSeconds(0.8f * Pace);
            if (!run.IsCurrent(step)) yield break;
            float pts = run.ScoreTapStep(step);
            sim.Sheet.ShowFeedback(true, step, pts);
        }

        // ------------------------------------------------------------------ step events
        void ApplyEvent(string ev)
        {
            switch (ev)
            {
                case "reset":
                    ward.Seizing = false;
                    ward.SetOxygen(false);
                    pumpRate = 0; pumpRunning = false; ward.SetPump(0, false);
                    syringeFill = 0; ward.SetSyringeFill(0);
                    assessed.Clear();
                    break;
                case "seizure_on": ward.Seizing = true; Haptics.Seizure(); nextSeizureBuzz = Time.time + 1.6f; break;
                case "seizure_off": ward.Seizing = false; break;
                case "seizure_brief": StartBriefSeizure(); break;
                case "syringe_empty": syringeFill = 0; ward.SetSyringeFill(0); break;
                case "pump_reset": pumpRate = 0; pumpRunning = false; ward.SetPump(0, false); break;
                case "timeskip":
                    assessed.Clear();
                    sim.Toast("4 hours later", 3.5f * Pace);
                    break;
                case "recovery":
                    ward.SetOxygen(true);
                    break;
            }
        }

        // The brief seizure restores the vitals after 4 s. It is stopped when the step changes or the explorer
        // opens, otherwise it would overwrite the vitals of the next step (or of the explorer).
        Coroutine briefCo;
        Vitals briefBefore;

        void StartBriefSeizure()
        {
            StopBriefSeizure();
            briefCo = sim.StartCoroutine(BriefSeizure());
        }

        void StopBriefSeizure()
        {
            if (briefCo == null) return;
            sim.StopCoroutine(briefCo);
            briefCo = null;
            ward.Seizing = false;
            briefBefore.loc = "Post-ictal, drowsy";
            monitor.SetTarget(briefBefore);
        }

        IEnumerator BriefSeizure()
        {
            ward.Seizing = true;
            var before = monitor.Target;
            briefBefore = before;
            var t = before; t.hr = 126; t.spo2 = 92; t.loc = "Seizing"; monitor.SetTarget(t);
            yield return new WaitForSeconds(4f * Pace);
            briefCo = null;
            ward.Seizing = false;
            before.loc = "Post-ictal, drowsy";
            monitor.SetTarget(before);
        }

        // ------------------------------------------------------------------ camera moves and replay
        /// <summary>What the 3D camera looks at during a step: "targets", an item id, "face" or null (overview).</summary>
        static string FocusKey(ScenarioStep step, Vitals from, bool hasFrom)
        {
            if (step.Kind == StepKind.Tap && step.Targets != null && step.Targets.Length > 0) return "targets";
            if (step.Kind == StepKind.Pump) return "pump";
            switch (step.OnEnter)
            {
                case "seizure_on": case "seizure_off": case "seizure_brief": case "recovery": return "face";
                case "timeskip": return "monitor";
            }
            if (hasFrom && step.Vitals.HasValue)
            {
                var v = step.Vitals.Value;
                if (Mathf.Abs(v.hr - from.hr) > 6f || Mathf.Abs(v.sys - from.sys) > 8f || Mathf.Abs(v.spo2 - from.spo2) > 2f || Mathf.Abs(v.rr - from.rr) > 2f)
                    return "monitor";
            }
            return null;
        }

        /// <summary>Smooth camera move to the part of the bedside this step is about (3D view only).</summary>
        void FocusCamera(ScenarioStep step)
        {
            var orbit = sim.Modes.Current as FreeOrbitMode;
            if (orbit == null || !orbit.enabled || ward == null) return;
            float dur = ARSimController.CamDur(1.4f);
            string key = FocusKey(step, stepFromVitals, hasFromVitals);
            if (key == null) { orbit.FlyHome(dur); return; }
            Vector3 p;
            float dist, yaw = 200f, pitch = 30f;
            if (key == "targets")
            {
                var pts = step.Targets.Where(t => ward.Items.ContainsKey(t)).Select(t => ward.FocusPoint(t)).ToList();
                if (pts.Count == 0) { orbit.FlyHome(dur); return; }
                p = pts.Aggregate(Vector3.zero, (a, b) => a + b) / pts.Count;
                float spread = pts.Max(q => (q - p).magnitude);
                dist = Mathf.Clamp(1.4f + spread * 2.2f, 1.5f, orbit.OverviewDistance);
                if (p.x > 0.6f) yaw = 175f;
                else if (p.x < -0.8f) yaw = 220f;
            }
            else
            {
                p = ward.FocusPoint(key);
                switch (key)
                {
                    case "face": dist = 1.5f; yaw = 220f; pitch = 34f; break;
                    case "monitor": dist = 1.9f; yaw = 215f; pitch = 18f; break;
                    case "pump": dist = 1.7f; yaw = 222f; pitch = 16f; break;
                    default: dist = 1.9f; break;
                }
            }
            orbit.FlyTo(yaw, pitch, dist, p, dur);
        }

        /// <summary>Plays the step's camera move, animation and vitals change again. Scoring is not touched.</summary>
        public void Replay(ScenarioStep step)
        {
            if (replayCo != null) sim.StopCoroutine(replayCo);
            replayCo = sim.StartCoroutine(ReplayRoutine(step));
        }

        IEnumerator ReplayRoutine(ScenarioStep step)
        {
            Haptics.Tap();
            var orbit = sim.Modes.Current as FreeOrbitMode;
            if (orbit != null && orbit.enabled) orbit.FlyHome(0f);      // start from the overview
            if (step.Vitals.HasValue && hasFromVitals) monitor.SetTarget(stepFromVitals, true);
            if (step.OnEnter == "seizure_on") ward.Seizing = false;
            yield return new WaitForSeconds(0.35f * Pace);

            FocusCamera(step);
            if (step.Vitals.HasValue)
            {
                var v = step.Vitals.Value;
                if (ward.OxygenOn) v.spo2 = Mathf.Max(v.spo2, monitor.Target.spo2);
                monitor.SetTarget(v);
            }
            switch (step.OnEnter)
            {
                case "seizure_on": ward.Seizing = true; Haptics.Seizure(); nextSeizureBuzz = Time.time + 1.6f; break;
                case "seizure_brief": StartBriefSeizure(); break;
                case "timeskip": sim.Toast("4 hours later", 3.5f * Pace); break;
                case "recovery": ward.SetOxygen(true); break;
            }
            if (step.Kind == StepKind.Tap && step.Targets != null && step.Targets.Contains("knee") && run.Tapped.Contains("knee"))
            {
                yield return new WaitForSeconds(ARSimController.CamDur(1.4f));
                ward.Kick(monitor.Target.reflex);
            }
            replayCo = null;
        }
    }
}
#endif
