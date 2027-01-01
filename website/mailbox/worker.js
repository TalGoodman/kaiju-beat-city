// The mailbox. It takes messages from the feedback page, checks them and stores them.
// Nobody can read messages through it: it only accepts new ones and deletes one for its sender.

export const LIMITS = { shortest: 3, longest: 1000, perHour: 5, perDay: 300, body: 10000 };
const KINDS = ['problem', 'idea', 'praise'];
const HOUR = 3600;

const answer = (status, body) => new Response(JSON.stringify(body), {
  status,
  headers: { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff' },
});
const refuse = (status, error) => answer(status, { error });

const hex = bytes => Array.from(new Uint8Array(bytes), b => b.toString(16).padStart(2, '0')).join('');
const bytes = text => new TextEncoder().encode(text);
const scramble = async text => hex(await crypto.subtle.digest('SHA-256', bytes(text)));

async function scrambleWithKey(key, text) {
  const made = await crypto.subtle.importKey('raw', bytes(key), { name: 'HMAC', hash: 'SHA-256' }, false, ['sign']);
  return hex(await crypto.subtle.sign('HMAC', made, bytes(text)));
}

/** One home often has billions of the newer, long addresses. Their first half is what stays the same. */
export function home(address) {
  if (!address.includes(':')) return address;
  const [front, back] = address.toLowerCase().split('::');
  const start = front ? front.split(':') : [], end = back ? back.split(':') : [];
  const all = back === undefined ? start : [...start, ...Array(Math.max(0, 8 - start.length - end.length)).fill('0'), ...end];
  return all.slice(0, 4).map(part => part.replace(/^0+(?=.)/, '')).join(':');
}

/** Plain text only: no invisible characters, and none that turn the writing direction around. */
export function clean(text) {
  return text.normalize('NFC').replace(/\r\n?/g, '\n')
    .replace(/[\u0000-\u0009\u000b-\u001f\u007f-\u009f]/g, ' ')
    .replace(/[\u00ad\u200b\u200e\u200f\u202a-\u202e\u2060-\u2069\ufeff]|[\u{e0000}-\u{e007f}]/gu, '')
    .replace(/\n{3,}/g, '\n\n').trim();
}

async function isPerson(token, env) {
  const reply = await fetch('https://challenges.cloudflare.com/turnstile/v0/siteverify', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ secret: env.TURNSTILE_SECRET, response: token }),
  });
  return (await reply.json()).success === true;
}

async function receive(letter, request, env) {
  if (!KINDS.includes(letter.kind) || typeof letter.text !== 'string' || letter.text.length > LIMITS.longest) return refuse(400, 'text');
  const text = clean(letter.text);
  if (text.length < LIMITS.shortest || text.length > LIMITS.longest) return refuse(400, 'text');
  const version = typeof letter.version === 'string' && /^\d{1,3}(\.\d{1,3}){1,2}$/.test(letter.version) ? letter.version : null;
  if (typeof letter.token !== 'string' || !letter.token || letter.token.length > 2048) return refuse(403, 'person');
  if (!await isPerson(letter.token, env)) return refuse(403, 'person');

  const now = Math.floor(Date.now() / 1000), day = new Date().toISOString().slice(0, 10);
  const sender = await scrambleWithKey(env.SENDER_KEY, home(request.headers.get('CF-Connecting-IP') || 'unknown'));
  const code = btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(16)))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=/g, '');
  const secret = await scramble(code);

  // Counting and storing happen in one go, so that many messages at once can't slip past the limits.
  const [stored] = await env.DB.batch([
    env.DB.prepare(`INSERT INTO messages (day, kind, version, text, delete_code) SELECT ?, ?, ?, ?, ?
      WHERE (SELECT COUNT(*) FROM senders WHERE code = ? AND at > ?) < ? AND (SELECT COUNT(*) FROM messages WHERE day = ?) < ?`)
      .bind(day, letter.kind, version, text, secret, sender, now - HOUR, LIMITS.perHour, day, LIMITS.perDay),
    env.DB.prepare('INSERT INTO senders (code, at) SELECT ?, ? WHERE EXISTS (SELECT 1 FROM messages WHERE delete_code = ?)').bind(sender, now, secret),
  ]);
  if (stored.meta.changes !== 1) {
    const sent = await env.DB.prepare('SELECT COUNT(*) AS n FROM senders WHERE code = ? AND at > ?').bind(sender, now - HOUR).first('n');
    return sent >= LIMITS.perHour ? refuse(429, 'often') : refuse(503, 'full');
  }
  return answer(201, { code });
}

async function remove(letter, env) {
  if (typeof letter.code !== 'string' || !/^[\w-]{22}$/.test(letter.code)) return refuse(404, 'gone');
  const done = await env.DB.prepare('DELETE FROM messages WHERE delete_code = ?').bind(await scramble(letter.code)).run();
  return done.meta.changes === 1 ? answer(200, {}) : refuse(404, 'gone');
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (!url.pathname.startsWith('/api/')) return env.ASSETS.fetch(request);
    if (url.pathname === '/api/check' && request.method === 'GET') return answer(200, { sitekey: env.TURNSTILE_SITEKEY });

    const job = { '/api/feedback': receive, '/api/delete': (letter, _, env) => remove(letter, env) }[url.pathname];
    if (!job) return refuse(404, 'unknown');
    if (request.method !== 'POST') return refuse(405, 'method');
    // Only the website's own pages may use the mailbox, not other websites.
    if (request.headers.get('Origin') !== url.origin) return refuse(403, 'origin');
    if (!/^application\/json\b/i.test(request.headers.get('Content-Type') || '')) return refuse(415, 'type');
    if (!(Number(request.headers.get('Content-Length') || NaN) <= LIMITS.body)) return refuse(413, 'size');

    let letter;
    try { letter = JSON.parse(await request.text()); } catch { return refuse(400, 'text'); }
    if (!letter || typeof letter !== 'object') return refuse(400, 'text');
    try { return await job(letter, request, env); } catch { return refuse(500, 'broken'); }
  },

  /** Keeps the promises on the feedback page about how long things are stored. */
  async scheduled(event, env) {
    await env.DB.batch([
      env.DB.prepare('DELETE FROM senders WHERE at <= ?').bind(Math.floor(Date.now() / 1000) - HOUR),
      env.DB.prepare("DELETE FROM messages WHERE spam_since <= date('now', '-30 days')"),
      env.DB.prepare("DELETE FROM messages WHERE day <= date('now', '-12 months')"),
    ]);
  },
};
