# ADR 0002: WebView2 browser host

- Status: Accepted
- Decision: Embed the actual public ChatGPT website with Microsoft.Web.WebView2 and the Evergreen Runtime.
- Reason: The app must use normal website functionality and the user's existing website account, not an API client.
- Consequence: The remote site and identity provider control compatibility. Runtime initialization and auth behavior must be accepted manually.
