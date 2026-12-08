using System.Collections.Generic;
using System.Text.RegularExpressions;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Stretches the wait-based pauses inside enemy recovery/idle states, which is
    /// what controls the gap between one attack and the next.
    /// </summary>
    internal class EnemySpacing : MonoBehaviour
    {
        private static readonly Regex RecoveryState =
            new Regex("recover|pause|cooldown|cool down|breather", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly HashSet<PlayMakerFSM> _scanned = new HashSet<PlayMakerFSM>();
        private readonly List<KeyValuePair<FsmFloat, float>> _targets = new List<KeyValuePair<FsmFloat, float>>();
        private float _lastMultiplier = -1f;
        private int _lastCount = -1;
        private float _timer;

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f)
            {
                return;
            }

            _timer = 0.5f;
            Scan();
            Apply();
        }

        private void Scan()
        {
            List<PlayMakerFSM> list = PlayMakerFSM.FsmList;
            if (list == null)
            {
                return;
            }

            for (int i = list.Count - 1; i >= 0; i--)
            {
                PlayMakerFSM fsm = list[i];
                if (fsm == null || _scanned.Contains(fsm))
                {
                    continue;
                }

                _scanned.Add(fsm);

                if (fsm.GetComponentInParent<HealthManager>() == null
                    || fsm.GetComponentInParent<HeroController>() != null)
                {
                    continue;
                }

                Collect(fsm);
            }
        }

        private void Collect(PlayMakerFSM fsm)
        {
            FsmState[] states = fsm.FsmStates;
            if (states == null)
            {
                return;
            }

            HealthManager manager = fsm.GetComponentInParent<HealthManager>();
            string enemyName = manager != null ? manager.gameObject.name : fsm.gameObject.name;

            foreach (FsmState state in states)
            {
                if (state == null || string.IsNullOrEmpty(state.Name))
                {
                    continue;
                }

                // Exact table first; the regex only covers enemies the manifest
                // does not know about yet.
                StateKind kind = EnemyManifest.Classify(enemyName, fsm.FsmName, state.Name);
                bool recovery = kind == StateKind.Recovery
                    || (kind == StateKind.Unknown
                        && RecoveryState.IsMatch(state.Name)
                        && !EnemyState.IsAppearanceName(state.Name));

                if (!recovery)
                {
                    continue;
                }

                FsmStateAction[] actions = state.Actions;
                if (actions == null)
                {
                    continue;
                }

                foreach (FsmStateAction action in actions)
                {
                    if (action is Wait wait && wait.time != null)
                    {
                        _targets.Add(new KeyValuePair<FsmFloat, float>(wait.time, wait.time.Value));
                    }
                    else if (action is WaitRandom random && random.timeMin != null && random.timeMax != null)
                    {
                        _targets.Add(new KeyValuePair<FsmFloat, float>(random.timeMin, random.timeMin.Value));
                        _targets.Add(new KeyValuePair<FsmFloat, float>(random.timeMax, random.timeMax.Value));
                    }
                }
            }
        }

        private void Apply()
        {
            float mult = AssistPlugin.EnableRecoveryDelay.Value
                ? Mathf.Clamp(AssistPlugin.RecoveryDelayMultiplier.Value, 1f, 4f)
                : 1f;

            // Reapply every scan: enemies discovered after the first pass must get
            // the current multiplier too, and disabling restores the base values.
            foreach (KeyValuePair<FsmFloat, float> target in _targets)
            {
                if (target.Key != null)
                {
                    target.Key.Value = target.Value * mult;
                }
            }

            if (_targets.Count != _lastCount || !Mathf.Approximately(mult, _lastMultiplier))
            {
                _lastCount = _targets.Count;
                _lastMultiplier = mult;
                if (_targets.Count > 0)
                {
                    AssistPlugin.Log.LogInfo($"Enemy spacing: {_targets.Count} waits scaled x{mult:0.00}");
                }
            }
        }
    }
}
