# [Meitou] Patient Self Aid (QoL)

Independent MeitouClient adaptation of [Patient Self Aid (QoL)](https://steamcommunity.com/sharedfiles/filedetails/?id=3812149895) by LEOPARD / xxxLEOPARDxxx, adapted by KaizOrenji with AI-assisted development.

A conscious, standing patient can help with their own treatment while a medic is already treating them, using available kits, including robotic prostheses. Independent implementation of documented v4/v5 behaviour; later original features are not claimed. Updated for the native robot repair order in Meitou 0.53.

Requires **MeitouClient 0.53.0** and the original Workshop mod. Enable the original first, then this code-only port below it. The original RE_Kenshi native DLL is not used by Meitou; its own FCS data stays with the original subscription. This package contains no original author data, native DLL, artwork or configuration files. Its own FCS file has zero records and a dependency on the original mod. No duplicate data definitions.

34/34 CPU fixture checks passed in each of English and French with official Meitou 0.53.0 libraries, real loader, ordinary and robotic self-aid, retry limits and medical save data. The original code initially failed the robotic test; corrected using the new native TreatOrder.Robot flag and retested. Full game session and graphics remain unvalidated. Earlier 0.25 edition stays separate. This is an unofficial beta, not an endorsed port. See BUILD.md and PROVENANCE.md.
0.2.4: splint-only treatment is excluded and stale robot-only treatment scopes are cleaned up. See CHANGELOG.md.
