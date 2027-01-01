# The mailbox

It takes messages from the feedback page (`public/feedback.html`) and stores them in a database at
Cloudflare. Nothing can be read through it.

- `worker.js`: checks a message, stores it, and deletes it for its sender.
- `schema.sql`: what is stored.
- `local.mjs`: runs the website and the mailbox on your own computer. You need Node.js 22.13 or newer.
- `test.mjs`: the tests.

```bash
node website/mailbox/local.mjs
```

```bash
node --test website/mailbox/test.mjs
```

**Put changes online**, with Wrangler installed and connected to the Cloudflare account, from the `website` folder:

```bash
wrangler deploy
```

**Passwords:** there are two, and neither is in this repo. Cloudflare keeps them: `TURNSTILE_SECRET` belongs
to the check for humans, and `SENDER_KEY` is a long random text that scrambles internet addresses.
