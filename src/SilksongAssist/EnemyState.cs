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

        internal static bool IsAttacking(GameObject enemy)
        {
            foreach (FsmState state in ActiveStates(enemy))
            {
                if (Attacking.IsMatch(state.Name) && !Benign.IsMatch(state.Name))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsAnticipating(GameObject enemy)
        {
            foreach (FsmState state in ActiveStates(enemy))
            {
                string name = state.Name;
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

        private static IEnumerable<FsmState> ActiveStates(GameObject go)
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
                    yield return state;
                }
            }
        }
    }
}
