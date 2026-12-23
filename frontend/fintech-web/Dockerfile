# Build context: frontend/fintech-web
#   docker build -t fintech/web:dev frontend/fintech-web

# ---------- build ----------
FROM node:26-alpine AS build
WORKDIR /app
# CI: no interactive prompts, no persistent build cache inside the image.
ENV CI=true NG_CLI_ANALYTICS=false

# Dependencies first, so this layer is reused until package*.json change. The npm cache mount keeps
# downloaded packages between builds. --ignore-scripts: no third-party install scripts run; the
# native tools the build needs (esbuild) come as prebuilt platform packages.
COPY package.json package-lock.json ./
RUN --mount=type=cache,id=npm,target=/root/.npm,sharing=locked npm ci --ignore-scripts --no-audit --no-fund

# Only what the build needs, so editing nginx.conf or docs does not rebuild the app.
COPY angular.json tsconfig.json tsconfig.app.json ./
COPY public public
COPY src src
RUN npx ng build --configuration production

# ---------- runtime ----------
# nginx serves the static app and proxies /api to the gateway, so the browser sees one origin.
FROM nginxinc/nginx-unprivileged:1.29-alpine AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/fintech-web/browser /usr/share/nginx/html
EXPOSE 8080
