using System;
using UnityEngine;

namespace Zhuzbai.Platformer
{
    internal static class ReleaseConfiguration
    {
        private const string PrivacyPolicyUrl = "[PUBLIC_PRIVACY_POLICY_HTTPS_URL]";
        internal static bool HasPrivacyPolicy => Uri.TryCreate(PrivacyPolicyUrl, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps;

        internal static void OpenPrivacyPolicy()
        {
            if (HasPrivacyPolicy) Application.OpenURL(PrivacyPolicyUrl);
        }
    }
}
