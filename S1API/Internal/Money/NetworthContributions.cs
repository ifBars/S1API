#if IL2CPPMELON
using NativeMoneyManager = Il2CppScheduleOne.Money.MoneyManager;
#elif MONOMELON
using NativeMoneyManager = ScheduleOne.Money.MoneyManager;
#endif

using System;
using S1API.Logging;
using S1API.Money;

namespace S1API.Internal.Money
{
    internal static class NetworthContributions
    {
        internal static event Func<float>? Calculate;

        private static readonly Log Logger = new Log("NetworthContributions");
        private static NativeMoneyManager? _legacyManager;
        private static Action<object>? _legacyCallbacks;
        private static bool _warnedAboutLegacyCast;

        internal static void AddLegacy(NativeMoneyManager manager, Action<object> callback)
        {
            if (_legacyManager != manager)
            {
                _legacyManager = manager;
                _legacyCallbacks = null;
            }
            _legacyCallbacks += callback;
        }

        internal static void RemoveLegacy(NativeMoneyManager manager, Action<object> callback)
        {
            if (_legacyManager == manager)
                _legacyCallbacks -= callback;
        }

        internal static void ClearLegacy(NativeMoneyManager manager)
        {
            if (_legacyManager != manager)
                return;

            _legacyManager = null;
            _legacyCallbacks = null;
        }

        internal static float Apply(NativeMoneyManager manager, float total)
        {
            var legacy = _legacyManager == manager ? _legacyCallbacks : null;
            if (legacy != null)
            {
                var contribution = new NetworthContribution();
                foreach (Action<object> callback in legacy.GetInvocationList())
                {
                    try { callback(contribution); }
                    catch (InvalidCastException ex)
                    {
                        if (!_warnedAboutLegacyCast)
                        {
                            _warnedAboutLegacyCast = true;
                            Logger.Warning($"A legacy net worth callback could not cast its argument. Game 0.4.8 removed the native accumulator. Use Money.AddNetworthContribution instead. {ex.Message}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"Legacy net worth callback failed: {ex}");
                    }
                }
                total += contribution.value;
            }

            var calculate = Calculate;
            if (calculate != null)
            {
                foreach (Func<float> callback in calculate.GetInvocationList())
                {
                    try { total += callback(); }
                    catch (Exception ex)
                    {
                        Logger.Error($"Net worth contribution failed: {ex}");
                    }
                }
            }

            return total;
        }
    }
}
