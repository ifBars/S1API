using System;
using System.Collections.Generic;
using S1API.Entities;
using S1API.Lifecycle;
using S1API.Logging;

namespace S1API.Internal.Dialogues
{
    /// <summary>
    /// INTERNAL: Continue holds per NPC dialogue and the continue press requested from code.
    /// </summary>
    internal static class DialogueHolds
    {
        private static readonly Log Logger = new Log("DialogueFlow");

        internal sealed class Hold : IDisposable
        {
            internal readonly object Owner;
            internal readonly string Name;
            internal readonly Func<bool> Condition;
            // True after a press was blocked by this hold, so the block is logged once and the release once.
            internal bool Blocking;

            internal Hold(object owner, string name, Func<bool> condition)
            {
                Owner = owner;
                Name = name;
                Condition = condition;
            }

            public void Dispose()
            {
                if (Holds.Remove(this))
                    Debug($"Continue hold on {Name} removed.");
            }
        }

        private static readonly List<Hold> Holds = new List<Hold>();
        private static bool _lifecycleHooked;

        /// <summary>A continue press requested by <see cref="global::S1API.Dialogues.DialogueFlow.TryContinue"/>, applied on the next canvas update.</summary>
        internal static bool PendingContinue;

        internal static Action<string, string>? LogSinkForTesting;

        internal static int Count => Holds.Count;

        internal static IDisposable Add(object owner, string name, Func<bool> condition)
        {
            if (owner == null)
                throw new ArgumentNullException(nameof(owner));
            if (condition == null)
                throw new ArgumentNullException(nameof(condition));
            EnsureLifecycleHook();
            var hold = new Hold(owner, name, condition);
            Holds.Add(hold);
            Debug($"Continue hold on {name} added.");
            return hold;
        }

        /// <summary>
        /// True when a hold whose owner satisfies <paramref name="matches"/> is active. A hold whose owner match or
        /// condition throws (for example after its NPC was destroyed) is removed with one error, so a broken mod
        /// cannot lock a conversation or log on every press; the other holds keep working.
        /// </summary>
        internal static bool IsHeld(Func<object, bool> matches)
        {
            for (int i = 0; i < Holds.Count; i++)
            {
                var hold = Holds[i];
                bool held;
                try
                {
                    if (!matches(hold.Owner))
                        continue;
                    held = hold.Condition();
                }
                catch (Exception ex)
                {
                    Holds.RemoveAt(i--);
                    Error($"Continue hold on {hold.Name} threw and was removed; continue presses for it go through: {ex}");
                    continue;
                }
                if (!held)
                {
                    if (hold.Blocking)
                    {
                        hold.Blocking = false;
                        Debug($"Continue hold on {hold.Name} released; the press goes through.");
                    }
                    continue;
                }
                if (!hold.Blocking)
                {
                    hold.Blocking = true;
                    Debug($"Continue on {hold.Name} is held; the dialogue stays open.");
                }
                return true;
            }
            return false;
        }

        /// <summary>Takes the requested press, if any, so it is applied once.</summary>
        internal static bool TakePendingContinue()
        {
            if (!PendingContinue)
                return false;
            PendingContinue = false;
            Debug("Continue pressed from code.");
            return true;
        }

        /// <summary>Drops a requested press because the dialogue closed before the next canvas update.</summary>
        internal static void DropPendingContinue()
        {
            if (!PendingContinue)
                return;
            PendingContinue = false;
            Debug("Continue from code dropped: the dialogue closed before the press was applied.");
        }

        /// <summary>
        /// Removes every hold and the pending press. Holds match the NPC dialogue of the world they were added in,
        /// so after a scene change they could never match again.
        /// </summary>
        internal static void ClearForSceneChange()
        {
            int count = Holds.Count;
            Holds.Clear();
            PendingContinue = false;
            if (count > 0)
                Debug($"Continue holds removed on the scene change: {count}.");
        }

        internal static void ResetForTesting()
        {
            Holds.Clear();
            PendingContinue = false;
            LogSinkForTesting = null;
        }

        private static void EnsureLifecycleHook()
        {
            if (_lifecycleHooked)
                return;
            _lifecycleHooked = true;
            GameLifecycle.OnPreSceneChange += ClearForSceneChange;
        }

        // Default-off: these trace routine hold and press state and must stay out of the console.
        private static void Debug(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("debug", message);
            else Logger.Debug(message);
        }

        private static void Error(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("error", message);
            else Logger.Error(message);
        }
    }
}
