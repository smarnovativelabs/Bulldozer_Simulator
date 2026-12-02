using System.Collections.Generic;
using UnityEngine;

namespace Bulldozer.Services
{
    // Player-journey analytics on top of the existing Firebase + Tenjin outbox (QuarryOnlineServices.Event).
    // Once(): a funnel step sent a single time per install, named "funnel_NN_step" so Firebase funnels sort in
    // play order. Send(): a repeatable gameplay event. Both are cheap (no per-frame work, cached flags) and
    // purely observational: they never change gameplay or saves.
    public static class QuarryFunnel
    {
        const int RecentLimit = 256;
        static readonly HashSet<string> sent = new HashSet<string>();
        // Last events fired this session; lets Editor tests see events the outbox ignores in the Editor.
        public static readonly List<string> Recent = new List<string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { sent.Clear(); Recent.Clear(); }
        static string Key(string step) => Bulldozer.UI.QuarryUIFeedback.PreferencePrefix + "Funnel." + step;

        public static bool Once(string step, long value = 0)
        {
            if (sent.Contains(step)) return false;
            sent.Add(step);
            if (PlayerPrefs.GetInt(Key(step), 0) == 1) return false;
            PlayerPrefs.SetInt(Key(step), 1); PlayerPrefs.Save();
            Send("funnel_" + step, value);
            return true;
        }

        public static void Send(string name, long value = 0)
        {
            Recent.Add(name + "=" + value); if (Recent.Count > RecentLimit) Recent.RemoveAt(0);
            if (Debug.isDebugBuild) Debug.Log("[Funnel] " + name + " " + value);
            QuarryOnlineServices.Instance?.Event(name, value);
        }

        // Milestone excavations become funnel steps; every completion is also a plain event.
        public static void ExcavationComplete(long excavation)
        {
            Send("excavation_complete", excavation);
            switch (excavation)
            {
                case 1: Once("10_excavation_1_done", excavation); break;
                case 2: Once("11_excavation_2_done", excavation); break;
                case 3: Once("12_excavation_3_done", excavation); break;
                case 5: Once("13_excavation_5_done", excavation); break;
                case 10: Once("14_excavation_10_done", excavation); break;
            }
        }

        // Editor/testing helper: forget which steps this device already sent.
        public static void ClearForTests(IEnumerable<string> steps)
        {
            foreach (var step in steps) { sent.Remove(step); PlayerPrefs.DeleteKey(Key(step)); }
            PlayerPrefs.Save(); Recent.Clear();
        }
    }
}
