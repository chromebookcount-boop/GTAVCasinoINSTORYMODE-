using System;
using System.Collections.Generic;
using GTA;
using GTA.Native;

namespace GTAMod
{
    /// <summary>
    /// Pumping screen-fade teleport scheduler.
    /// SHVDN scripts share a single game fiber, so blocking waits (Thread.Sleep) freeze
    /// every script. This scheduler issues the fade natives and drives the teleport from
    /// the main script tick, letting the game pump normally between fade and teleport.
    /// </summary>
    public static class FadeHelper
    {
        private class Step
        {
            public int TriggerTime;
            public Action Action;
        }

        private static readonly List<Step> _pending = new List<Step>();

        /// <summary>
        /// Fades the screen out, teleports once the fade is complete, then fades back in.
        /// </summary>
        public static void FadeOutAndTeleport(int fadeDurationMs, Action teleport)
        {
            int now = Game.GameTime;
            Function.Call(Hash.DO_SCREEN_FADE_OUT, fadeDurationMs);
            int teleportAt = now + fadeDurationMs + 100;
            _pending.Add(new Step { TriggerTime = teleportAt, Action = teleport });
            _pending.Add(new Step { TriggerTime = teleportAt + fadeDurationMs, Action = () => Function.Call(Hash.DO_SCREEN_FADE_IN, fadeDurationMs) });
        }

        /// <summary>
        /// Runs any scheduled steps whose time has passed. Call once per script tick.
        /// </summary>
        public static void Tick()
        {
            if (_pending.Count == 0) return;

            int now = Game.GameTime;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                Step step = _pending[i];
                if (now >= step.TriggerTime)
                {
                    _pending.RemoveAt(i);
                    try
                    {
                        step.Action();
                    }
                    catch (Exception ex)
                    {
                        ModLogger.Error("FadeHelper.Tick", ex);
                    }
                }
            }
        }

        public static void Clear()
        {
            _pending.Clear();
        }
    }
}
