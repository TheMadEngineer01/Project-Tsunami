// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2027 The Mad Engineer
namespace ProjectTsunami.Runtime
{
    internal static class CastoffPrivacy
    {
        internal const int DefaultOptOut = 1;
        internal const string Reporter = "f4dcc35ea82cf0d10de9695347cba61fa75bc1dbda32abc0cc17625592dba20d";
        internal static bool Allow(bool exception, int optOut)
        {
            return !exception || optOut == 0;
        }
    }
}
