// Runs the website and its mailbox on your own computer, to try them out: node mailbox/local.mjs
// Then open http://localhost:8787. Messages stay in memory and are gone when you stop it.
// http://localhost:8787/list shows them. That page exists only here, not online.
import { createServer } from 'node:http';
import { readFileSync, existsSync, statSync } from 'node:fs';
import { extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';
import { DatabaseSync } from 'node:sqlite';
import worker from './worker.js';

const here = fileURLToPath(new URL('.', import.meta.url)), site = join(here, '..', 'public');
const TYPES = { '.html': 'text/html; charset=utf-8', '.css': 'text/css', '.js': 'text/javascript', '.webp': 'image/webp', '.png': 'image/png', '.jpg': 'image/jpeg' };

/** Behaves like Cloudflare's database, as far as the mailbox uses it. */
export function database() {
  const db = new DatabaseSync(':memory:');
  db.exec(readFileSync(join(here, 'schema.sql'), 'utf8'));
  const prepare = (sql, values = []) => ({
    bind: (...given) => prepare(sql, given),
    run: async () => { const done = db.prepare(sql).run(...values); return { success: true, meta: { changes: Number(done.changes) } }; },
    first: async column => { const row = db.prepare(sql).get(...values); return row ? (column ? row[column] : row) : null; },
    all: async () => ({ results: db.prepare(sql).all(...values) }),
  });
  return {
    prepare,
    batch: async jobs => {
      db.exec('BEGIN');
      try { const done = []; for (const job of jobs) done.push(await job.run()); db.exec('COMMIT'); return done; } catch (error) { db.exec('ROLLBACK'); throw error; }
    },
  };
}

/** The extra headers that Cloudflare adds to the pages, from public/_headers. */
function extras(path) {
  const found = {};
  let on = false;
  for (const line of readFileSync(join(site, '_headers'), 'utf8').split('\n')) {
    if (/^\S/.test(line)) on = new RegExp('^' + line.trim().replace(/[.]/g, '\\.').replace(/\*/g, '.*') + '$').test(path);
    else if (on && line.includes(':')) found[line.slice(0, line.indexOf(':')).trim()] = line.slice(line.indexOf(':') + 1).trim();
  }
  return found;
}

const assets = {
  async fetch(request) {
    const url = new URL(request.url), path = decodeURIComponent(url.pathname);
    if (path.endsWith('.html')) return new Response(null, { status: 307, headers: { Location: path.replace(/(index)?\.html$/, '') + url.search } });
    let file = join(site, normalize(path === '/' ? '/index.html' : path)), status = 200;
    if (!extname(file) && existsSync(file + '.html')) file += '.html';
    if (!file.startsWith(site) || path === '/_headers' || !existsSync(file) || statSync(file).isDirectory()) { file = join(site, '404.html'); status = 404; }
    return new Response(readFileSync(file), { status, headers: { 'Content-Type': TYPES[extname(file)] || 'application/octet-stream', ...extras(path) } });
  },
};

const escape = text => String(text ?? '').replace(/[&<>"']/g, sign => `&#${sign.charCodeAt(0)};`);
async function list(db) {
  const { results } = await db.prepare('SELECT * FROM messages ORDER BY id DESC').all();
  return `<!DOCTYPE html><meta charset="utf-8"><title>Messages</title><style>body{font:16px system-ui;margin:40px}td,th{text-align:left;padding:8px 16px;border-top:1px solid #ccc;vertical-align:top}td:last-child{white-space:pre-wrap}</style>
<h1>${results.length} messages</h1><table><tr><th>Number<th>Day<th>Kind<th>Version<th>Text</tr>${results.map(m => `<tr><td>${m.id}<td>${m.day}<td>${m.kind}<td>${escape(m.version || 'not known')}<td>${escape(m.text)}</tr>`).join('')}</table>`;
}

/** Cloudflare's published test keys: everybody counts as a person. */
export const settings = db => ({ DB: db, ASSETS: assets, TURNSTILE_SITEKEY: '1x00000000000000000000AA', TURNSTILE_SECRET: '1x0000000000000000000000000000000AA', SENDER_KEY: 'only for trying out' });

export function serve(port, env) {
  return new Promise(done => {
    const server = createServer(async (incoming, outgoing) => {
      const body = []; for await (const part of incoming) body.push(part);
      const request = new Request(`http://${incoming.headers.host}${incoming.url}`, {
        method: incoming.method, headers: { ...incoming.headers, 'CF-Connecting-IP': '127.0.0.1' },
        body: ['GET', 'HEAD'].includes(incoming.method) ? undefined : Buffer.concat(body),
      });
      const reply = incoming.url === '/list' ? new Response(await list(env.DB), { headers: { 'Content-Type': 'text/html; charset=utf-8' } }) : await worker.fetch(request, env);
      outgoing.writeHead(reply.status, Object.fromEntries(reply.headers));
      outgoing.end(Buffer.from(await reply.arrayBuffer()));
    }).listen(port, '127.0.0.1', () => done(server));
  });
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  await serve(8787, settings(database()));
  console.log('The website: http://localhost:8787\nThe messages: http://localhost:8787/list\nTo stop: Ctrl+C');
}
