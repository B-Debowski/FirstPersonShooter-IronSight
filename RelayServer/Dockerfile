FROM node:20-alpine
WORKDIR /app
COPY package.json server.js ./
EXPOSE 7778
ENV PORT=7778
CMD ["node", "server.js"]
