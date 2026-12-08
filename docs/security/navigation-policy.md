# Navigation and origin policy

## Embedded trust set

The embedded top-level origin set is exact and HTTPS-only:

| Origin | Use |
|---|---|
| `https://chatgpt.com:443` | Public ChatGPT website |
| `https://auth.openai.com:443` | OpenAI sign-in service |

The effective origin comparison normalizes the DNS hostname (case and a terminal dot) and effective port. It rejects non-HTTPS schemes, user information, malformed absolute URIs, and alternate ports. A subdomain such as `foo.chatgpt.com` is not implicitly trusted. The trust set is deliberately a top-level navigation policy, not an assertion that these are the only hosts used by page subresources.

OpenAI's network recommendations list many service, CDN, identity-provider, and file-serving hosts for connectivity. A network allowlist does not establish that every listed host must render as a top-level page, so these hosts are not copied into ChatOverlay's embedded trust set. ChatGPT uploads/downloads remain ordinary website resource flows and are not promoted to trusted top-level destinations.

## Navigation decisions

- Initial navigation and recovery are application initiated and may target only the embedded trust set. Recovery additionally restores only a `chatgpt.com/c/...` URI without query or fragment; otherwise it returns to the home page.
- Redirects remain embedded only while their destination is in the exact trust set. Redirects to any unverified origin are blocked; they never launch another application.
- A direct user-initiated HTTPS link outside the trust set may be opened in the system default browser only after a native confirmation that displays the normalized origin. URLs with query strings, fragments, user information, or sensitive path segments are blocked. Windows shell execution is used only for the confirmed HTTPS URL association; ChatOverlay never launches a command interpreter or constructs a shell command.
- User-initiated popups for exact trusted origins get a separate short-lived WebView2 using the same `CoreWebView2Environment` and profile. Nested/non-user initiated popups are blocked. Eligible untrusted popup destinations use the same confirmation flow.
- Paths containing callback/authentication indicators (`assertion`, `auth`, `bearer`, `callback`, `code`, `credential`, `jwt`, `key`, `login`, `oauth`, `password`, `saml`, `secret`, `session`, `signature`, `sso`, `state`, `token`) are not forwarded to the system browser. This is a conservative heuristic rather than a complete secret detector; arbitrary opaque path values remain a residual risk. Query and fragment values are never logged.

## Sign-in compatibility and bounded discovery

OpenAI documents Google, Microsoft and Apple as sign-in methods, but its published network allowlist does not identify which top-level redirects a particular sign-in flow uses. Those provider origins therefore remain unverified and are not wildcarded. If a supported sign-in choice is blocked, use this local, opt-in diagnostic procedure to identify only the origin:

```powershell
$env:CHATOVERLAY_NAV_DIAGNOSTICS = '1'
.\scripts\run.ps1
```

In ChatOverlay, manually follow only the sign-in action you intend to use. The opt-in diagnostic emits the normalized origin, policy disposition and short reason only. It never emits URL path, query, fragment, form content, cookies, tokens or conversation text. Stop the app, then inspect only matching diagnostic lines:

```powershell
Select-String -Path "$env:LOCALAPPDATA\ChatOverlay\Logs\startup.log" -Pattern 'Navigation policy:' | Select-Object -Last 50
Remove-Item Env:CHATOVERLAY_NAV_DIAGNOSTICS -ErrorAction SilentlyContinue
```

Do not share the full startup log. An origin observed locally is evidence for review, not automatic approval: check the provider and purpose, then add an exact HTTPS origin only with a documented need and regression test. The existing ChatGPT profile is used as-is; this procedure does not inspect profile files or authentication data.

The native host does not bypass provider restrictions. An unsupported or unverified redirect remains blocked until reviewed. Successful top-level navigation does not guarantee that every website-controlled asynchronous feature has finished rendering.
