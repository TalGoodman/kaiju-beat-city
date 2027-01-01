// The mailbox. It takes messages from the feedback page, checks them and stores them.
// Nobody can read messages through it: it only accepts new ones and deletes one for its sender.

export const LIMITS = { shortest: 3, longest: 1000, perHour: 5, perBlock: 10, perDay: 300, body: 10000 };
const KINDS = ['problem', 'idea', 'praise'];
const CODE = /^[\w-]{22}$/;
const HOUR = 3600, SLOT = 600;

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

/**
 * Who counts as one sender, and how much they may send in an hour. One home often has billions of the newer, long
 * addresses. So those are counted by how they begin: once for what a home usually gets, and once for the most it gets.
 */
export function senders(address) {
  if (!address.includes(':')) return [[address, LIMITS.perHour]];
  const [front, back] = address.toLowerCase().split('::');
  const start = front ? front.split(':') : [], end = back ? back.split(':') : [];
  const all = back === undefined ? start : [...start, ...Array(Math.max(0, 8 - start.length - end.length)).fill('0'), ...end];
  const [a, b, c, d] = all.map(part => parseInt(part, 16) || 0), block = [a, b, c].map(part => part.toString(16)).join(':');
  return [[`${block}:${(d >> 8).toString(16)}xx`, LIMITS.perHour], [block, LIMITS.perBlock]];
}

// Two invisible signs belong to emoji. They stay, but only where an emoji needs them.
const EMOJI = /(?<=\p{Extended_Pictographic})\ufe0f|(?<=[0-9#*])\ufe0f(?=\u20e3)|(?<=(?:\p{Extended_Pictographic}|\p{Emoji_Modifier})\ufe0f?)\u200d(?=\p{Extended_Pictographic})/u;
const HIDDEN = /[\p{Cf}\p{Co}\p{Cs}\p{Default_Ignorable_Code_Point}\u2800\u{1d159}]/u;
const ALL_HIDDEN = new RegExp(`(${EMOJI.source})|${HIDDEN.source}`, 'gu');

/** Only what a reader can see: no invisible characters, none that turn the writing direction around, and plain spaces. */
export function clean(text) {
  return text.normalize('NFC').replace(/\r\n?/g, '\n')
    .replace(/[\u0000-\u0009\u000b-\u001f\u007f-\u009f]/g, ' ')
    .replace(ALL_HIDDEN, '$1')
    .replace(/[^\S\n]+/g, ' ').replace(/ ?\n ?/g, '\n')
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
  // Counted like the database does it, where an emoji is one character.
  if ([...text.replace(/\s/g, '')].length < LIMITS.shortest || text.length > LIMITS.longest) return refuse(400, 'text');
  // The sender's page makes up the code for the delete link, so it still has it when our answer gets lost.
  if (typeof letter.code !== 'string' || !CODE.test(letter.code)) return refuse(400, 'code');
  const version = typeof letter.version === 'string' && /^\d{1,3}(\.\d{1,3}){1,2}$/.test(letter.version) ? letter.version : null;
  if (typeof letter.token !== 'string' || !letter.token || letter.token.length > 2048) return refuse(403, 'person');
  if (!await isPerson(letter.token, env)) return refuse(403, 'person');

  const now = Math.floor(Date.now() / 1000), day = new Date().toISOString().slice(0, 10);
  const since = now - HOUR, about = now - now % SLOT; // Not the exact time of sending.
  const from = await Promise.all(senders(request.headers.get('CF-Connecting-IP') || 'unknown')
    .map(async ([name, limit]) => ({ code: await scrambleWithKey(env.SENDER_KEY, name), limit })));
  const secret = await scramble(letter.code);
  const SENT = '(SELECT COUNT(*) FROM senders WHERE code = ? AND at > ?)';

  // Counting and storing happen in one go, so that many messages at once can't slip past the limits.
  const [stored] = await env.DB.batch([
    env.DB.prepare(`INSERT INTO messages (day, kind, version, text, delete_code) SELECT ?, ?, ?, ?, ?
      WHERE ${from.map(() => `${SENT} < ?`).join(' AND ')} AND (SELECT COUNT(*) FROM messages WHERE day = ?) < ?`)
      .bind(day, letter.kind, version, text, secret, ...from.flatMap(({ code, limit }) => [code, since, limit]), day, LIMITS.perDay),
    ...from.map(({ code }) => env.DB.prepare('INSERT INTO senders (code, at) SELECT ?, ? WHERE EXISTS (SELECT 1 FROM messages WHERE delete_code = ?)').bind(code, about, secret)),
  ]);
  if (stored.meta.changes !== 1) {
    for (const { code, limit } of from) if (await env.DB.prepare(`SELECT ${SENT} AS n`).bind(code, since).first('n') >= limit) return refuse(429, 'often');
    return refuse(503, 'full');
  }
  return answer(201, {});
}

async function remove(letter, env) {
  if (typeof letter.code !== 'string' || !CODE.test(letter.code)) return refuse(404, 'gone');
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
