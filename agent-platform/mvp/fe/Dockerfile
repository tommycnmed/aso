ARG NX_PROJECT

FROM node:22-bookworm-slim AS build
ARG NX_PROJECT
ENV CI=true
WORKDIR /workspace
COPY package*.json ./
RUN npm ci --no-audit --no-fund --ignore-scripts
COPY . .
RUN npx nx build "$NX_PROJECT" --configuration=production

FROM nginx:alpine
ARG NX_PROJECT
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /workspace/dist/apps/${NX_PROJECT}/browser /usr/share/nginx/html
EXPOSE 80