// For the brush tests alone, until src/index.ts routes /api/brushes itself: the same worker, with the
// brush calls in front.
import { brushes } from "../src/brush";
import worker, { type Env } from "../src/index";

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const [api, kind, id, action, extra] = new URL(request.url).pathname.split("/").slice(1);
    return api === "api" && kind === "brushes" ? brushes(request, env, [id, action, extra]) : worker.fetch(request, env);
  },
};
