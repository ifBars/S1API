using System;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: Decides how a dealer's saved state is restored during load.
    /// </summary>
    /// <remarks>
    /// Since game 0.4.8, <c>Dealer.SetIsRecruited</c> reads its greeting through <c>NPC.DialogueHandler</c>, which
    /// native <c>NPC.Awake</c> assigns. On a save load, S1API reaches a custom dealer before its network spawn runs
    /// <c>Awake</c>, so the call throws after it has already set <c>IsRecruited</c>. Every later call then returns
    /// early and the dealer never gets its trade, cash and customer dialogue choices.
    /// </remarks>
    internal static class DealerLoadRestorePolicy
    {
        /// <summary>
        /// Returns whether recruiting a saved dealer has to wait for native <c>Awake</c>.
        /// </summary>
        internal static bool MustWaitForNativeAwake(bool hasDialogueHandler) => !hasDialogueHandler;

        /// <summary>
        /// Runs one part of the restore and reports its failure, so the parts after it still run.
        /// </summary>
        /// <returns>True when the part completed.</returns>
        internal static bool TryRestorePart(string part, Action restore, Action<string, Exception> reportFailure)
        {
            try
            {
                restore();
                return true;
            }
            catch (Exception ex)
            {
                reportFailure(part, ex);
                return false;
            }
        }

        /// <summary>
        /// Recruits a dealer whose recruited flag was already restored before native <c>Awake</c>.
        /// </summary>
        /// <remarks>
        /// The native call does nothing while the flag is set, so it is cleared first. The flag is set again when the
        /// call throws, so the next save still stores the dealer as recruited.
        /// </remarks>
        internal static void RecruitAfterNativeAwake(Action<bool> setRecruitedFlag, Action recruit)
        {
            setRecruitedFlag(false);
            try
            {
                recruit();
            }
            catch
            {
                setRecruitedFlag(true);
                throw;
            }
        }
    }
}
