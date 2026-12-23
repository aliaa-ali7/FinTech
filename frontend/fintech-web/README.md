# fintech-web

The Angular web app of the FinTech platform. See the main [README](../../README.md#frontend) for the design
(auth flow, interceptor, idempotency, error handling) and how to run it.

```bash
npm ci
npm start                    # http://localhost:4200, /api is proxied to the gateway on :5000
npm test -- --watch=false    # unit tests (Vitest)
npm run build                # production build in dist/fintech-web/browser
```
