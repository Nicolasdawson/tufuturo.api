# Greenfield template checklist
Stack: .NET 8 API on Cloud Run, React on Cloudflare Pages, Supabase (Postgres + Auth), GitHub Actions deploys.
Legend: [x] done in this repo, [ ] todo, (H) needs a human, (A) an agent can do from `infra/`.

## Decisions
- [x] Hosting: Cloud Run + Cloudflare Pages + Supabase (no Oracle, no Azure).
- [ ] (H) **Auth decision.** "Bearer token created with a clientId" is ambiguous. Current default: FE signs in via Supabase (supabase-js), sends the
      access token as a Bearer, API validates it via JWKS and can allow-list `client_id`. If you instead want machine-style
      `client_id` + secret -> token exchange, Supabase can't do client_credentials and we'd add our own `/auth/token` endpoint (a secret can't live in a browser).
- [ ] (H) GCP region: us-central1 (free tier) vs southamerica-west1 (closer to Chile).
- [ ] (H) Domain name; FE and API subdomains.

## Code (this repo)
- [x] `API/Dockerfile`, `.dockerignore` (port 8080, non-root)
- [x] `/health` endpoint; HTTPS redirect only in dev; sensitive EF logging only in dev
- [x] JWT bearer validation (Supabase JWKS), `ApiClient` policy, `Auth:Enabled` flag (default off)
- [ ] Build & run locally to verify (dotnet SDK was not available in the authoring sandbox; code is uncompiled)
- [ ] Apply `[Authorize(Policy="ApiClient")]` or set `Auth__Enabled=true`; mark public endpoints `[AllowAnonymous]`
- [ ] Support `ConnectionStrings__DefaultConnection` in Supabase pooler format; migrate to EF/SQL migrations
- [ ] Make CORS accept multiple origins (currently a single string)
- [ ] Integration tests against the deployed URL (Postman collection exists)

## Specs (infra/specs)
- [x] gcp.yaml, cloudflare.yaml, supabase.yaml, github.yaml, infra/README.md runbook
- [ ] (H) Fill placeholders; (A) provision Supabase -> GCP -> GitHub vars -> bootstrap deploy -> Cloudflare

## CI/CD
- [x] `ci.yml`: build + docker build on PRs
- [x] `deploy-api.yml`: main -> Artifact Registry -> Cloud Run via keyless WIF, smoke test `/health`
- [x] `infra/templates/frontend-deploy-cloudflare.yml` for the FE repo (preview URLs on PRs)
- [ ] Create FE repo from React template; add the workflow
- [ ] Branch protection on `main`; required check `build`
- [ ] Retire `.github/workflows/main_tufuturo-api.yml` (Azure) after cutover

## Cutover & ops
- [ ] Budget alert + Artifact Registry cleanup
- [ ] Supabase free projects pause after inactivity: add a keep-alive or accept it
- [ ] Turn auth on; verify 401 without token, 200 with token

## Turning this into the reusable skill/agents (next phase)
- [ ] Extract placeholders into a `new-project` skill: scaffold API + FE + infra specs + workflows
- [ ] `provision` agent that runs infra/README.md from the specs
- [ ] `deploy-check` agent that verifies the "Done when" list
