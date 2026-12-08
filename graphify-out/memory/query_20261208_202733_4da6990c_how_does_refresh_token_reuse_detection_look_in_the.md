---
type: "query"
date: "2026-12-08T20:27:33.593522+00:00"
question: "How does refresh token reuse detection look in the graph and in the tests?"
contributor: "graphify"
outcome: "useful"
source_nodes: ["AuthService", "RevokeFamilyAsync", "RefreshToken", "ISecurityAuditLog", "RefreshTokenTests"]
---

# Q: How does refresh token reuse detection look in the graph and in the tests?

## Answer

AuthService.RefreshAsync (AuthService.cs L42) reuse branch L47-56: token.IsRevoked -> RevokeFamilyAsync (single UPDATE of the family's active tokens, L141) -> ISecurityAuditLog.RecordAsync(RefreshTokenReuseDetected) (L51) -> LogWarning -> 401 invalid_refresh_token. Graph has RefreshAsync->RevokeFamilyAsync (L50), ->RecordAsync (L51, INFERRED), ->FindAsync, ->InvalidRefreshToken, but not the IsRevoked/IsExpired/Rotate calls on the local token variable, so the decision point is invisible. Tests: integration Reusing_a_rotated_token_revokes_the_whole_family (RefreshTokenTests.cs L49: replay 401, successor 401, other login 200), Concurrent_rotation_of_the_same_token_lets_only_one_win (L140), Parallel_refreshes_with_one_token_succeed_at_most_once_and_never_500 (L161), AuditLogTests L214 (reuse event recorded), unit Rotate_issues_a_successor (UnitTests RefreshTokenTests L38), black-box B31 (Invoke-BlackBoxTests.ps1 L315-322). No mutation test (M1-M5 target other rules). In the graph the integration tests reach the service only through HTTP helpers (PostRefreshAsync), so their paths to AuthService run through Task/AuthResponse; B31 is not a node; four doc concepts on reuse detection have no code edges.

## Outcome

- Signal: useful

## Source Nodes

- AuthService
- RevokeFamilyAsync
- RefreshToken
- ISecurityAuditLog
- RefreshTokenTests