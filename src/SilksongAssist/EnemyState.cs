using System.Collections.Generic;
using System.Text.RegularExpressions;
using HutongGames.PlayMaker;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Reads PlayMaker state directly instead of trusting animation names: an
    /// enemy is attacking when its active state looks like an attack, and it is
    /// winding up when its state leads into one of those attack states.
    /// </summary>
    internal static class EnemyState
    {
        private static readonly Regex Attacking =
            new Regex("attack|slash|stab|lunge|charge|roll|spit|shoot|fire|bite|swipe|strike|pounce|leap|dash|" +
                      "slam|smash|swing|throw|cast|hammer|club|claw|sting|beam|burst",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex Benign =
            new Regex("check|range|test|idle|pause|recover|walk|patrol|search|alert|turn|land|fall",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex Anticipating =
            new Regex("antic|windup|wind up|telegraph|tell|prep|ready|raise|aim|gather",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Spawn and entrance states lead into attacks but are not wind-ups; slowing
        // them makes enemies visibly late to exist, which reads as a stutter.
        private static readonly Regex Appearing =
            new Regex("spawn|appear|emerge|birth|awaken|wake|rise|hatch|dormant|sleep|unfurl|roost|intro",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal static bool IsAppearanceName(string name)
        {
            return !string.IsNullOrEmpty(name) && Appearing.IsMatch(name);
        }

        internal static bool IsAppearing(GameObject enemy)
        {
            foreach (ActiveEntry entry in ActiveStates(enemy))
            {
                if (IsAppearanceName(entry.State.Name))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsAttacking(GameObject enemy)
        {
            foreach (ActiveEntry entry in ActiveStates(enemy))
            {
                string name = entry.State.Name;
                StateKind kind = EnemyManifest.Classify(enemy.name, entry.Fsm.FsmName, name);
                if (kind == StateKind.Attack)
                {
                    return true;
                }

                if (kind != StateKind.Unknown)
                {
                    continue;
                }

                if (Attacking.IsMatch(name) && !Benign.IsMatch(name))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class AttackStateCacheEntry
        {
            public GameObject Enemy;
            public bool HasAttack;
        }

        private static readonly Dictionary<int, AttackStateCacheEntry> AttackStateCache =
            new Dictionary<int, AttackStateCacheEntry>();

        /// <summary>
        /// Some enemies have no attack at all - walking into Hornet is their only
        /// damage. Contact immunity must not disarm those completely.
        /// </summary>
        internal static bool HasAttackStates(GameObject enemy)
        {
            if (enemy == null)
            {
                return true;
            }

            int id = enemy.GetInstanceID();
            if (AttackStateCache.TryGetValue(id, out AttackStateCacheEntry entry) && entry.Enemy == enemy)
            {
                return entry.HasAttack;
            }

            bool hasAttack = false;
            PlayMakerFSM[] fsms = enemy.GetComponentsInChildren<PlayMakerFSM>(true);
            for (int i = 0; i < fsms.Length && !hasAttack; i++)
            {
                PlayMakerFSM fsm = fsms[i];
                if (fsm == null || fsm.Fsm == null || fsm.FsmStates == null)
                {
                    continue;
                }

                FsmState[] states = fsm.FsmStates;
                for (int j = 0; j < states.Length; j++)
                {
                    string name = states[j] == null ? null : states[j].Name;
                    if (!string.IsNullOrEmpty(name) && Attacking.IsMatch(name) && !Benign.IsMatch(name))
                    {
                        hasAttack = true;
                        break;
                    }
                }
            }

            AttackStateCache[id] = new AttackStateCacheEntry { Enemy = enemy, HasAttack = hasAttack };
            return hasAttack;
        }

        internal static bool IsAnticipating(GameObject enemy)
        {
            foreach (ActiveEntry entry in ActiveStates(enemy))
            {
                FsmState state = entry.State;
                string name = state.Name;
                StateKind kind = EnemyManifest.Classify(enemy.name, entry.Fsm.FsmName, name);
                if (kind == StateKind.Anticipation)
                {
                    return true;
                }

                if (kind != StateKind.Unknown)
                {
                    continue;
                }

                if (Appearing.IsMatch(name))
                {
                    continue;
                }

                if (Anticipating.IsMatch(name))
                {
                    return true;
                }

                if (Benign.IsMatch(name) || Attacking.IsMatch(name))
                {
                    continue;
                }

                // No telling name? Then judge by where the state leads: a state
                // whose only future is "Slam" is a wind-up regardless of its label.
                FsmTransition[] transitions = state.Transitions;
                if (transitions == null)
                {
                    continue;
                }

                for (int i = 0; i < transitions.Length; i++)
                {
                    string to = transitions[i] == null ? null : transitions[i].ToState;
                    if (!string.IsNullOrEmpty(to) && Attacking.IsMatch(to))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private struct ActiveEntry
        {
            public PlayMakerFSM Fsm;
            public FsmState State;
        }

        private static IEnumerable<ActiveEntry> ActiveStates(GameObject go)
        {
            if (go == null)
            {
                yield break;
            }

            PlayMakerFSM[] fsms = go.GetComponentsInChildren<PlayMakerFSM>(true);
            for (int i = 0; i < fsms.Length; i++)
            {
                PlayMakerFSM fsm = fsms[i];
                if (fsm == null || fsm.Fsm == null)
                {
                    continue;
                }

                FsmState state = fsm.Fsm.ActiveState;
                if (state != null && !string.IsNullOrEmpty(state.Name))
                {
                    yield return new ActiveEntry { Fsm = fsm, State = state };
                }
            }
        }
    }
}
