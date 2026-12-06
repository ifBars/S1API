namespace S1API.Money
{
    /// <summary>Holds the running contribution shared by legacy net worth callbacks for one calculation.</summary>
    public sealed class NetworthContribution
    {
        internal NetworthContribution() { }

        /// <summary>Gets the sum of changes applied by legacy callbacks so far.</summary>
        // Preserve the native member spelling for legacy callbacks that use dynamic or reflection.
        public float value { get; private set; }

        /// <summary>Adds an amount to the legacy callbacks' contribution.</summary>
        /// <param name="change">The signed amount to add.</param>
        public void ChangeValue(float change) => value += change;
    }
}
