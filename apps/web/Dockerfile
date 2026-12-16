# syntax=docker/dockerfile:1
FROM node:22-alpine AS build
RUN corepack enable
WORKDIR /app
# .pnpmfile.cjs is part of the lockfile (its checksum), so --frozen-lockfile needs it.
COPY package.json pnpm-lock.yaml .pnpmfile.cjs ./
RUN pnpm install --frozen-lockfile
COPY . .
# The browser calls the game service directly, so this URL is baked in at build time.
ARG VITE_GAME_URL=http://localhost:8080
ENV VITE_GAME_URL=$VITE_GAME_URL
RUN pnpm build

FROM nginx:1-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
