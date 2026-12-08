# Infra runbook (for the agent that provisions resources)

Stack: **Cloud Run** (.NET 8 API) + **Cloudflare Pages** (React) + **Supabase** (Postgres/Auth). Deploys from GitHub Actions.
Specs in `infra/specs/*.yaml` are the source of truth. Fill every `<placeholder>` first; ask the human for anything marked DECISION.
Never commit secrets. Humans enter secret values; agents only create the empty slots.

Order: 1 Supabase -> 2 GCP -> 3 GitHub -> 4 first deploy -> 5 Cloudflare -> 6 domain/CORS -> 7 enable auth.

## 2. GCP (specs/gcp.yaml)
```bash
gcloud projects create $PROJECT && gcloud billing projects link $PROJECT --billing-account=$BILLING
gcloud services enable run.googleapis.com artifactregistry.googleapis.com secretmanager.googleapis.com iamcredentials.googleapis.com sts.googleapis.com --project $PROJECT
gcloud artifacts repositories create containers --repository-format=docker --location=$REGION --project $PROJECT
gcloud iam service-accounts create api-runtime --project $PROJECT
gcloud iam service-accounts create github-deployer --project $PROJECT
# roles + actAs + WIF pool/provider/binding exactly as in gcp.yaml (attribute_condition locks it to the repo)
gcloud secrets create db-connection-string --replication-policy=automatic --project $PROJECT   # human adds the value
```
First deploy (bootstrap) so the service exists; CI updates it afterwards:
```bash
gcloud run deploy tufuturo-api --image=us-docker.pkg.dev/cloudrun/container/hello --region=$REGION \
  --service-account=api-runtime@$PROJECT.iam.gserviceaccount.com --allow-unauthenticated \
  --min-instances=0 --max-instances=2 --cpu=1 --memory=512Mi --port=8080 \
  --set-env-vars="ASPNETCORE_ENVIRONMENT=Production,CorsFrontEnd=https://$FE_DOMAIN,Auth__Enabled=false,Auth__Authority=https://$SUPABASE_REF.supabase.co/auth/v1" \
  --set-secrets="ConnectionStrings__DefaultConnection=db-connection-string:latest"
```
Free-tier guardrails: min instances 0, max instances 2, request-based billing, a $5 budget alert, Artifact Registry cleanup policy.

## 3. GitHub (specs/github.yaml)
```bash
gh variable set GCP_PROJECT_ID --body "$PROJECT"   # ...repeat for every variable in the spec
```
## 5. Cloudflare (specs/cloudflare.yaml)
```bash
npx wrangler pages project create tufuturo-fe --production-branch main
```
FE repo gets `infra/templates/frontend-deploy-cloudflare.yml` as `.github/workflows/deploy.yml`.

## Done when
- Push to `main` touching `API/**` deploys a new Cloud Run revision and `/health` returns 200.
- Push to FE `main` publishes to Cloudflare Pages; PRs get preview URLs.
- FE origin is in `CorsFrontEnd`; Supabase `site_url` matches the FE domain.
