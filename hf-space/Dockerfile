FROM node:20-alpine

WORKDIR /app

COPY package.json ./
RUN npm install --omit=dev

COPY index.js ./

ENV PORT=7860
ENV PUBLIC_RELAY=true

EXPOSE 7860

CMD ["node", "index.js"]
