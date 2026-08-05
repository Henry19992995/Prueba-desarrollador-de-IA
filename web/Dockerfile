FROM node:22-alpine AS deps

WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

FROM node:22-alpine AS build

WORKDIR /app
COPY --from=deps /app/node_modules ./node_modules
COPY . .

# NEXT_PUBLIC_* se inlinea en el bundle del cliente EN EL BUILD, no en
# runtime: por eso son build args y no variables del contenedor. Los
# defaults apuntan a los puertos publicados por docker-compose, vistos
# desde el navegador del host.
ARG NEXT_PUBLIC_API_URL=http://localhost:8080
ARG NEXT_PUBLIC_AGENT_URL=http://localhost:8000
ENV NEXT_PUBLIC_API_URL=$NEXT_PUBLIC_API_URL \
    NEXT_PUBLIC_AGENT_URL=$NEXT_PUBLIC_AGENT_URL

RUN npm run build

FROM node:22-alpine AS runner

# Usuario sin privilegios, igual que en el resto de los servicios.
RUN adduser -D -u 1001 argos
WORKDIR /app
ENV NODE_ENV=production PORT=3000 HOSTNAME=0.0.0.0

COPY --from=build --chown=argos:argos /app/.next/standalone ./
COPY --from=build --chown=argos:argos /app/.next/static ./.next/static

USER argos
EXPOSE 3000
CMD ["node", "server.js"]
