---
type: "query"
date: "2026-12-08T20:22:23.817842+00:00"
question: "Why does SessionManager connect Session Manager Core to Booking Sweeper, Turkey Time Display and Refresh Token Rotation?"
contributor: "graphify"
outcome: "useful"
source_nodes: ["SessionManager", "ILogger", "TimeProvider", "TimeSpan", "ISessionStorage", "IAuthApi"]
---

# Q: Why does SessionManager connect Session Manager Core to Booking Sweeper, Turkey Time Display and Refresh Token Rotation?

## Answer

Expanded from original query via vocab: [session, manager, booking, sweeper, turkey, time, display, refresh, token, rotation, clock, provider]. Traversed SessionManager (src/BusTicket.Web/Auth/SessionManager.cs L16) neighbours. The bridges to Booking Sweeper, Turkey Time Display, Refresh Token Rotation and Auth and Company Test Helpers run only through shared framework type nodes: ILogger (L24), TimeProvider (L23), TimeSpan (L19), Task (L26). They are not real couplings; BusTicket.Web cannot reference the Application layer. Real collaborators: IAuthApi (L21), ISessionStorage (L22), JwtAuthenticationStateProvider (L76), AuthMessageHandler (L12). SessionManager is split into four nodes: the code class, an unresolved 'sessionmanager' node from Razor @inject in Login, Register, ChangePassword and MainLayout, and two doc concepts (docs/phase-5.md L23, docs/architecture.md L306) not linked to the code.

## Outcome

- Signal: useful

## Source Nodes

- SessionManager
- ILogger
- TimeProvider
- TimeSpan
- ISessionStorage
- IAuthApi