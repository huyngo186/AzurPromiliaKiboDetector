# Native toolbar interaction validation

The actual Electron window reported `HTCAPTION` for toolbar positions even though DOM `elementsFromPoint` and computed no-drag styles were correct. The overlapping official header drag rectangle caused the mismatch. Per-button CSS exclusions alone did not fix it.

While the drawer is open, the original header is explicitly non-draggable and an independent strip retains dragging only to the left of the drawer. Geometry follows the actual header/drawer bounds and resize events. Closing the drawer restores the original header. Controls use matching 40 CSS-pixel border boxes with explicit no-drag backgrounds/padding and pointer-event isolation.

`node tests/native_toolbar_hit_tests.js` uses trusted Chromium pointer input for 450 center/edge/blank-padding clicks across DPI scales 1 / 1.25 / 1.5 / 1.75 / 2 and CSS zoom 100% / 125%. It verifies search focus, gaps, bounds, direct drag exclusions and underlying action isolation. Node with WebSocket support and local Chrome are test-only dependencies. No test browser is needed by users.

Native launcher diagnostics confirmed client-area responses after exclusion. The user verified all toolbar blanks, checkbox cancel/recheck and uncovered window dragging. The checkbox's loaded-but-disabled state is also reproduced in the DOM fixture, which checks recovery and both toggle directions.

Diagnostic modules, native probes, events and runtime logs stay outside public source/release payloads. Temporary hooks are stopped and archived after verification.
