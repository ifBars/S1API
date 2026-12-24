using System;

namespace S1API.GameAccess
{
    /// <summary>
    /// Marks a member that hands a mod the game's own object, or accepts one, instead of an S1API wrapper.
    /// </summary>
    /// <remarks>
    /// The game type in the member's signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
    /// A mod that calls the member is tied to the runtime it was compiled for, so it either builds once per runtime
    /// and handles the difference itself, or is built with the S1Interop source compiler. S1API's compatibility checks
    /// allow game types only in the signatures of members that carry this attribute.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class DirectGameAccessAttribute : Attribute
    {
    }
}
