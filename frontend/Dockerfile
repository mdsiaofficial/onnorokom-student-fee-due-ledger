# Placeholder — the real frontend (React 19 + Vite) replaces this in a later step.
FROM node:26-alpine
WORKDIR /app
COPY . .
EXPOSE 3000
CMD ["sh", "-c", "mkdir -p /tmp/www && echo 'Student Fee Ledger frontend placeholder' > /tmp/www/index.html && cd /tmp/www && busybox httpd -f -p 3000"]
