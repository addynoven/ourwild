# Brush maker: what the builder has to do

1. **Colours in the world.** `git apply docs/requests/brush-scatter.patch` (Scatter.cs lays each growth's tint on
   what grows and widens the birches; `BrushColors.ScatterPaints` becomes true, so the preview stops doing it).
   Until then the colours show in the brush maker only, not where one paints.
2. **Sharing on the server.** In `server/src/index.ts`, `import { brushes } from "./brush";` and in `route()`,
   before `if (kind === "worlds")`: `if (kind === "brushes") return brushes(request, env, [id, action]);`.
   Then `server/test/brush.test.mjs` can start `src/index.ts`, and `test/brush-entry.ts` can go.
   Add the four calls to `server/README.md`: POST `/api/brushes`, GET and DELETE `/api/brushes/:id`, POST
   `/api/brushes/:id/report`. `admin.mjs` has no brush commands; the owner removes one with
   `npx wrangler kv key delete --binding WORLDS brush:<id> --remote`. Nothing is deployed.
3. **Recipe format, for `docs/DEVELOPING.md`** (all optional, old recipes are written byte for byte as before):
   `after` (the first brush's name), `tint` on a growth (none, snow, gold, rust, rose, lavender, sky, moss,
   char; not grass), pine `looks` 10 and 11 (birches). An older build of the game keeps such a layer but does
   not draw it.
4. **Fonts** (also for the map page): `Resources.Load<Font>("Fonts/Fraunces-Light")` and
   `"Fonts/Figtree-Medium"`, under `Features/Studio/Resources/Fonts`, credited in `CREDITS.md`.
5. **Screenshots** of a build are still needed: the page (B), its Brushes leaf, a painted patch of each of our
   twelve, at day and night, and `?b=<id>` against the local server. The preview patch borrows the world's
   materials (`Resources.FindObjectsOfTypeAll`) and swaps the ground maps for its own camera; none of that
   has run in Unity.
