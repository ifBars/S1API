using System;

namespace S1API.Internal.Products
{
    /// <summary>
    /// INTERNAL: Models the client-side ordering gate independently of FishNet.
    /// </summary>
    internal sealed class CustomProductManifestClientGate
    {
        private Action? _heldPlayerData;
        private bool _acknowledged;

        internal bool IsWaiting { get; private set; }

        internal void Begin(bool requiresValidation)
        {
            IsWaiting = requiresValidation;
            _acknowledged = false;
            _heldPlayerData = null;
        }

        internal bool AuthorizePlayerData(Action apply)
        {
            if (apply == null)
                throw new ArgumentNullException(nameof(apply));

            if (!IsWaiting)
                return true;

            if (_heldPlayerData == null)
                _heldPlayerData = apply;
            return false;
        }

        internal CustomProductManifestAcceptance Accept(
            string hostCompatibilityHash,
            string localCompatibilityHash,
            out Action? heldPlayerData)
        {
            heldPlayerData = null;
            if (!string.Equals(
                    hostCompatibilityHash,
                    localCompatibilityHash,
                    StringComparison.Ordinal))
            {
                return CustomProductManifestAcceptance.Incompatible;
            }

            // A client without local custom products does not wait for the manifest, but the host
            // still holds its player data until the acknowledgement. The first matching manifest
            // of a session is therefore always acknowledged, waiting or not.
            if (_acknowledged)
                return CustomProductManifestAcceptance.AlreadyAccepted;

            _acknowledged = true;
            IsWaiting = false;
            heldPlayerData = _heldPlayerData;
            _heldPlayerData = null;
            return CustomProductManifestAcceptance.Accepted;
        }

        internal void End()
        {
            IsWaiting = false;
            _acknowledged = false;
            _heldPlayerData = null;
        }
    }

    internal enum CustomProductManifestAcceptance
    {
        Accepted,
        AlreadyAccepted,
        Incompatible
    }
}
