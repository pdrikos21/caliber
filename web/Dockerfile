# The web app. The first stage builds it, the second one holds only the files and nginx.
FROM node:24-trixie-slim AS build
WORKDIR /app
COPY package.json package-lock.json ./
# The cache keeps the packages between two builds, so only the first one is slow.
RUN --mount=type=cache,target=/root/.npm npm ci --no-fund --no-audit
COPY . .
RUN npm run build

FROM nginx:stable-alpine
COPY nginx.conf /etc/nginx/nginx.conf
COPY --from=build /app/dist /srv/web
# The user without rights that the image brings along.
USER nginx
EXPOSE 8080
