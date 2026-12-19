using System;
using System.Collections.Generic;

namespace S1API.Internal.Entities.Suppliers
{
    /// <summary>
    /// Tracks custom suppliers whose setup failed so each failure is rolled back and reported once.
    /// </summary>
    internal sealed class SupplierSetupFailures
    {
        private readonly HashSet<int> _failedSuppliers = new HashSet<int>();

        internal bool IsFailed(int supplierKey) => _failedSuppliers.Contains(supplierKey);

        /// <summary>
        /// Records the final setup failure of a supplier and runs its rollback the first time.
        /// </summary>
        /// <returns>The error to report, or <see langword="null"/> when this supplier already failed.</returns>
        internal string? Record(
            int supplierKey,
            string supplierId,
            string reason,
            Action rollback)
        {
            if (!_failedSuppliers.Add(supplierKey))
                return null;

            string? rollbackError = null;
            try
            {
                rollback();
            }
            catch (Exception ex)
            {
                rollbackError = ex.Message;
            }

            return FormatError(supplierId, reason, rollbackError);
        }

        internal void Forget(int supplierKey) => _failedSuppliers.Remove(supplierKey);

        internal void Clear() => _failedSuppliers.Clear();

        /// <summary>
        /// Names the first supplier service that is not ready, in setup order.
        /// </summary>
        internal static string? FirstMissing(
            bool meetingReady,
            bool shopReady,
            bool vehicleReady,
            bool meetingDialogueReady,
            bool stashReady)
        {
            if (!meetingReady)
                return "its reserved meeting action could not be selected";
            if (!shopReady)
                return "its shop could not be created";
            if (!vehicleReady)
                return "its delivery vehicle is unavailable";
            if (!meetingDialogueReady)
                return "its meeting dialogue could not be prepared";
            if (!stashReady)
                return "its stash has no storage";
            return null;
        }

        internal static string FormatError(
            string supplierId,
            string reason,
            string? rollbackError)
        {
            string message =
                $"Custom supplier '{supplierId}' was not started: {reason.TrimEnd('.')}. " +
                "Its supplier features (meetings, stash, shop and deliveries) are disabled for this session.";
            return rollbackError == null
                ? message
                : $"{message} Cleanup was incomplete: {rollbackError}";
        }
    }
}
