using UnityEngine.Networking;

namespace Keystone
{
    /// <summary>
    /// (Since 0.14.0.) How a web request went, said in a way that means the same on the game's Unity (2019.4) and on Unity 6,
    /// which KSP Retooled runs on (the owner, 2026-12-18: "make all the mods compatible with ksp retooled"). A request's
    /// isNetworkError and isHttpError have been obsolete since Unity 2020.2, for its result, which 2019.4 does not have: a
    /// library built against the one cannot ask the other's. Its error (the words for what went wrong) and its responseCode
    /// (the server's answer, nought for none) are in both.
    /// </summary>
    internal static class Web
    {
        /// <summary>No answer from the server at all: a name that did not resolve, no connection, too long waiting.</summary>
        internal static bool Unreached(UnityWebRequest ask) => ask.responseCode <= 0 && !string.IsNullOrEmpty(ask.error);

        /// <summary>The server answered with an error (400 and up: not found, refused, its own trouble).</summary>
        internal static bool Refused(UnityWebRequest ask) => ask.responseCode >= 400;

        /// <summary>Anything that went wrong: no answer, an answer that is an error, or what came could not be read.</summary>
        internal static bool Failed(UnityWebRequest ask) => !string.IsNullOrEmpty(ask.error) || ask.responseCode >= 400;
    }
}
