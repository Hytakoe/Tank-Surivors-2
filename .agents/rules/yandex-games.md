\# Yandex Games \& Project Constraints (Tank Survivors 2)



1\. \*\*SDK \& YG2:\*\* Use existing `PluginYourGames` (YG2) APIs only. Never add 3rd-party auth, external payments, external ads, or hardcoded `games.s3.yandex.net` URLs. Do NOT scan `Assets/PluginYourGames/` unless explicitly asked.

2\. \*\*Focus, Pause \& Ads:\*\* Always pause gameplay (`Time.timeScale = 0`), mute/pause audio, and call `GameplayAPI.stop()` on tab blur / visibility hidden / ad open. Restore audio cleanly without requiring slider interaction on resume.

3\. \*\*WebGL Viewport \& UI:\*\*

&#x20;  - Support dynamic window resize and orientation changes without clipped/overlapping UI or browser scrollbars (use Unity `ScrollRect` for internal lists).

&#x20;  - Desktop active playfield must fill available area up to a max 2:1 aspect ratio; keep HUD clear of sticky-banner edges.

&#x20;  - Disable text selection, right-click context menu, and mobile long-tap menu on canvas.

&#x20;  - Custom loading template must hide Unity's mobile WebGL warning and call `LoadingAPI.ready()` only when interactive.

4\. \*\*Controls:\*\* Desktop keyboard bindings must be layout-independent (physical keys in `InputSystem\_Actions`). Mobile must be 100% touch/gesture playable. Tutorials must adapt prompts to `isMobile`.

5\. \*\*Saves, Auth \& Leaderboards:\*\*

&#x20;  - Guest mode with instant progress saving after every meta-action is mandatory. Auth prompt only on explicit button click with clear benefit text.

&#x20;  - Cache leaderboard `getEntries()` (SDK limit: 20 req / 5 min). Pack tank build into a compact `extraData` string with a safe fallback when empty.

6\. \*\*Localization \& Content:\*\*

&#x20;  - Language auto-detected via YG2 SDK. Never leave hardcoded UI/dialogue strings — route all text through the localization system.

&#x20;  - No runtime LLM/interactive AI; drone end-of-match lines must be pre-authored localized tables.

&#x20;  - No "Coming Soon" / unfinished placeholder buttons in UI.

7\. \*\*Size \& Naming Budget (<100 MB unpacked WebGL):\*\*

&#x20;  - Strictly ASCII filenames with NO spaces or Cyrillic in new assets/build files.

&#x20;  - Keep new 3D models low-poly and reuse `Mat\_MasterPalette` / `Mat\_EnvPalette` instead of adding per-model textures.

