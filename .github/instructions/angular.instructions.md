---
description: Angular 19 conventions for BullMonitor UI
applyTo: "ui/**/*.{ts,html,scss}"
---

# Angular Standards

## Components
- Standalone only (`standalone: true`) — no NgModules
- Use **signals** (`signal`, `computed`) for local state — no RxJS `BehaviorSubject`
- Chips and flag indicators: `MatChipsModule` + `MatTooltipModule`

## Structure
- API response shapes: `ui/src/app/core/models/*.model.ts`
- Services: `ui/src/app/core/services/*.service.ts`
- Feature components: `ui/src/app/features/{feature}/`

## Style
- SCSS scoped per component
- Use Material Design components from `@angular/material`
- Multi-line tooltips: use `matTooltipClass="multiline-tooltip"`
