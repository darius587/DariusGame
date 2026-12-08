using System;
using UnityEngine;

namespace Zhuzbai.Platformer
{
    internal static class ReleaseConfiguration
    {
        private const string PrivacyPolicyUrl = "https://darius587.github.io/DariusGame/privacy/";
        internal static bool HasPrivacyPolicy => Uri.TryCreate(PrivacyPolicyUrl, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps;

        internal static void OpenPrivacyPolicy()
        {
            if (HasPrivacyPolicy) Application.OpenURL(PrivacyPolicyUrl);
        }
    }
}

