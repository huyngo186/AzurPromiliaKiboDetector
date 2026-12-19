# AzurLua 0.2.18

Fixes native launcher toolbar controls responding only at text/edges. Electron's original header draggable region overlapped the drawer despite correct DOM hit boxes. Opening the drawer now excludes that original drag region and retains a separate drag strip on the uncovered left header. Closing the drawer restores the official header behavior.

Search and toolbar buttons have matching 40px border boxes, explicit no-drag padding/background rules, and isolated pointer events. Trusted pointer tests cover 450 center, edge and blank-padding clicks across five DPI scales and two zoom levels. Actual launcher diagnostics and user tests confirmed normal interaction and retained window dragging.

Fixes **加载模组** remaining disabled after state loading. The checkbox is locked only during its own request, state refreshes re-enable it, and stale reads cannot overwrite a later load choice. Cancel/recheck were verified in the actual launcher; its backend flag still applies to the next game launch and preserves module choices.

Temporary diagnostic code, probes and logs are excluded. Online downloads, automatic first-install integration and hash-verified restoration remain included. Fully exit/reopen the official launcher to load the new UI script. Author horizon8964; MIT. No mods or official launcher resources are bundled.
