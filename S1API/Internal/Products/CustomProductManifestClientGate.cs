using System;

namespace S1API.Internal.Products
{
    /// <summary>
    /// INTERNAL: Models the client-side ordering gate independently of FishNet.
    /// </summary>
    internal sealed class CustomProductManifestClientGate
    {
        private Action? _deferredPlayerDataRequest;
        private bool _acknowledged;

        internal bool IsWaiting { get; private set; }

        internal void Begin(bool requiresValidation)
        {
            IsWaiting = requiresValidation;
            _acknowledged = false;
            _deferredPlayerDataRequest = null;
        }

        internal bool AuthorizePlayerDataRequest(Action request)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if (!IsWaiting)
                return true;

            if (_deferredPlayerDataRequest == null)
                _deferredPlayerDataRequest = request;
            return false;
        }

        internal CustomProductManifestAcceptance Accept(
            string hostCompatibilityHash,
            string localCompatibilityHash,
            out Action? deferredPlayerDataRequest)
        {
            deferredPlayerDataRequest = null;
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
            deferredPlayerDataRequest = _deferredPlayerDataRequest;
            _deferredPlayerDataRequest = null;
            return CustomProductManifestAcceptance.Accepted;
        }

        internal void End()
        {
            IsWaiting = false;
            _acknowledged = false;
            _deferredPlayerDataRequest = null;
        }
    }

    internal enum CustomProductManifestAcceptance
    {
        Accepted,
        AlreadyAccepted,
        Incompatible
    }
}
