using System.Text.RegularExpressions;
using HutongGames.PlayMaker;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Reads the enemy's current PlayMaker state so we can tell a body standing
    /// around from a body that is actively swinging something.
    /// </summary>
    internal static class EnemyState
    {
        private static readonly Regex Attacking =
            new Regex("attack|slash|stab|lunge|charge|roll|spit|shoot|fire|bite|swipe|strike|pounce|leap|dash",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex Benign =
            new Regex("check|range|test|idle|pause|recover|walk|patrol|search|alert",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex Anticipating =
            new Regex("antic|windup|wind up|telegraph|tell|prep|ready|raise|aim|gather",
                RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal static bool IsAttacking(GameObject enemy)
        {
            if (enemy == null)
            {
                return false;
            }

            foreach (string state in ActiveStates(enemy))
            {
                if (Attacking.IsMatch(state) && !Benign.IsMatch(state))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsAnticipating(GameObject enemy)
        {
            if (enemy == null)
            {
                return false;
            }

            foreach (string state in ActiveStates(enemy))
            {
                if (Anticipating.IsMatch(state))
                {
                    return true;
                }
            }

            return false;
        }

        private static System.Collections.Generic.IEnumerable<string> ActiveStates(GameObject go)
        {
            PlayMakerFSM[] fsms = go.GetComponentsInChildren<PlayMakerFSM>(true);
            for (int i = 0; i < fsms.Length; i++)
            {
                PlayMakerFSM fsm = fsms[i];
                if (fsm == null)
                {
                    continue;
                }

                string state = fsm.ActiveStateName;
                if (!string.IsNullOrEmpty(state))
                {
                    yield return state;
                }
            }
        }
    }
}
