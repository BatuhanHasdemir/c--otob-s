---
type: "path_query"
date: "2026-12-08T20:26:06.238851+00:00"
question: "Path from the Login page to server-side refresh token rotation"
contributor: "graphify"
outcome: "useful"
source_nodes: ["Login.razor", "SessionManager", "AuthApi", "LoginRequest", "RefreshRequest", "AuthController", "AuthService", "RefreshToken"]
---

# Q: Path from the Login page to server-side refresh token rotation

## Answer

Shortest graph paths ran through framework types (NavigationManager, TimeProvider, TimeSpan) and namespace imports, so the real chain was checked hop by hop. Login: Login.razor LoginAsync (L70, edge missing: Razor call on injected SessionManager not resolved) -> SessionManager.LoginAsync -> IAuthApi.LoginAsync (SessionManager.cs L52) -> AuthApi.LoginAsync -> LoginRequest (AuthApi.cs L22, POST api/auth/login) -> AuthController.Login (L33) -> IAuthService.LoginAsync (L38) -> AuthService.LoginAsync -> StartSessionAsync (L39) -> RefreshToken.Issue (L128). Refresh: SessionManager.GetAccessTokenAsync (L133) -> RefreshAsync -> RefreshUnderGateAsync (L158) -> IAuthApi.RefreshAsync (L200) -> AuthApi.RefreshAsync -> RefreshRequest (L31, POST api/auth/refresh) -> AuthController.Refresh (L40) -> IAuthService.RefreshAsync (L45) -> AuthService.RefreshAsync -> RefreshToken.Rotate (AuthService.cs L71, edge missing: call on a local variable not resolved). The HTTP boundary is bridged only by the shared Contracts records LoginRequest and RefreshRequest.

## Outcome

- Signal: useful

## Source Nodes

- Login.razor
- SessionManager
- AuthApi
- LoginRequest
- RefreshRequest
- AuthController
- AuthService
- RefreshToken