# MoGuard shared UI

Import the twelve public components and their prop types from `@/components`.
Shared API unions live in `@/types/moguard`. `DrawerFrame` is internal and is
intentionally excluded from the barrels.

## Integration boundaries

- Pages own API requests, routing, notifications, configuration, and transaction state.
- Pass chat quotas and file limits from `GET /v1/config`; do not substitute demo limits in components.
- Drawers receive controlled `open`/`onOpenChange`. PIN, selected files, consent, and question answers are temporary local form state and reset when closed.
- `PinDrawer` calls `onComplete` once per completed entry. On an invalid PIN, pass `error`; the user can delete and re-enter digits. Set `isSubmitting` while awaiting the API.
- `ChatCheckDrawer` requires fresh consent after editing content or submitting. Pages must enforce backend consent, quota, and raw-content deletion; a UI checkbox cannot provide those guarantees. Do not persist original chat/files in local storage or logs. Closing during processing does not cancel the page-owned request.
- `AiVerifyDrawer` receives the purpose and questions from the parent. Changing the purpose or question set resets answers; nothing is preselected. Pass loading/submitting flags while requests are pending.
- `CountdownRing` has no timer or timeout side effect. The page computes remaining time from the server deadline and updates props.
- `GuardianCard.status` is a view status spanning invitations and approvals. Map the relevant API state in the page; pass backend `relationLabel` as `relationshipLabel` when applicable.
- `TransactionCard` uses UTC+7 regardless of the browser timezone. All monetary displays use Vietnamese grouping and `tabular-nums`.

## Public components

| Group | Components |
| --- | --- |
| Layout | `MobileShell`, `PageHeader`, `BottomNavigation` |
| Display | `MoneyAmount`, `StatusBadge`, `TransactionCard` |
| Transfer | `RiskPreviewCard`, `PinDrawer`, `ChatCheckDrawer`, `AiVerifyDrawer` |
| Guardian | `GuardianCard`, `CountdownRing` |

Each component file exports its `ComponentNameProps` interface. `StatusBadge`
also exports `BadgeVariant`; `BottomNavigation` exports `NavigationTab`.

Motion and colors are centralized in `src/index.css`. Hover styles are gated
to fine pointers. Reduced-motion disables scaling/pulsing and reduces drawer
motion; reduced-transparency removes overlay blur. Buttons retain visible
keyboard focus and touch targets of at least 44px.

Validation: `npm run build`, `npm run lint`, `npm run test`.
The component tests cover rendering contracts and boundary data; they do not
replace browser checks for drawer dragging, focus trapping, or touch keyboards.
