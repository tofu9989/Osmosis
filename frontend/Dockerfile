FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json .nuxtrc ./
# The postinstall step needs the sources; the build runs it anyway.
RUN npm ci --ignore-scripts
COPY . .
RUN npm run build

FROM node:24-alpine
WORKDIR /app
ENV NODE_ENV=production
COPY --from=build /app/.output .output
USER node
EXPOSE 3000
CMD ["node", ".output/server/index.mjs"]
