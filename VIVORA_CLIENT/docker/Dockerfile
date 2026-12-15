# VIVORA — imagem da SPA (ADR-0016). Contexto de build: VIVORA_CLIENT/
# Multi-stage: o Node faz o build de produção; só o nginx serve o resultado. O dev-server
# não entra na imagem — o deploy serve o build, não o `ng serve`.
# Nenhum segredo entra aqui: a imagem contém apenas o bundle estático (SEG-C01).

FROM node:26-alpine AS build
WORKDIR /app

# Camada de dependências: invalida quando o lockfile muda, não quando o código muda.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npm run build

FROM nginx:1.27-alpine AS runtime
COPY docker/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/VIVORA_CLIENT/browser /usr/share/nginx/html

# A porta interna é 80; o compose publica 4200 para preservar a URL de hoje.
EXPOSE 80
