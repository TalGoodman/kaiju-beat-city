// Tests the mailbox without Cloudflare: node --test mailbox/test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import worker, { LIMITS, clean, home } from './worker.js';
import { database, settings } from './local.mjs';

const SITE = 'https://game.example';
let asked = [];
globalThis.fetch = async (url, options) => {
  assert.equal(String(url), 'https://challenges.cloudflare.com/turnstile/v0/siteverify');
  const body = JSON.parse(options.body); asked.push(body);
  if (body.response === 'down') throw new Error('no connection');
  return Response.json({ success: body.response === 'person' });
};

const fresh = () => { asked = []; return settings(database()); };
const good = { kind: 'idea', text: 'Let Womp dance', version: '1.1.0', token: 'person' };
async function send(env, letter, { path = '/api/feedback', ip = '203.0.113.5', method = 'POST', headers = {} } = {}) {
  const body = typeof letter === 'string' ? letter : JSON.stringify(letter);
  const all = { Origin: SITE, 'Content-Type': 'application/json', 'Content-Length': String(Buffer.byteLength(body)), 'CF-Connecting-IP': ip, ...headers };
  for (const name of Object.keys(all)) if (all[name] === null) delete all[name];
  const reply = await worker.fetch(new Request(SITE + path, { method, headers: all, body: method === 'GET' ? undefined : body }), env);
  return { status: reply.status, ...(await reply.json()) };
}
const rows = async (env, table = 'messages') => (await env.DB.prepare(`SELECT * FROM ${table}`).all()).results;

test('stores a message, and nothing about its sender', async () => {
  const env = fresh(), reply = await send(env, good);
  assert.equal(reply.status, 201);
  assert.match(reply.code, /^[\w-]{22}$/);
  const [row] = await rows(env);
  assert.deepEqual(Object.keys(row), ['id', 'day', 'kind', 'version', 'text', 'delete_code', 'spam_since']);
  assert.deepEqual([row.kind, row.version, row.text, row.spam_since], ['idea', '1.1.0', 'Let Womp dance', null]);
  assert.match(row.day, /^\d{4}-\d\d-\d\d$/);
  const everything = JSON.stringify([await rows(env), await rows(env, 'senders')]);
  assert.ok(!everything.includes('203.0.113') && !everything.includes(reply.code));
  assert.ok(!JSON.stringify(asked).includes('203.0.113'), 'the address is not passed on either');
});

test('refuses wrong messages', async () => {
  const env = fresh();
  for (const wrong of [{ kind: 'spam' }, { kind: undefined }, { text: '' }, { text: '  \n ' }, { text: 'ab' }, { text: 7 }, { text: null }, { text: ['a', 'b', 'c'] },
    { text: 'x'.repeat(LIMITS.longest + 1) }, { text: '\u200b\u202e\u2066  ' }]) {
    assert.equal((await send(env, { ...good, ...wrong })).status, 400, JSON.stringify(wrong).slice(0, 60));
  }
  for (const raw of ['', '{', 'null', '7', '"text"']) assert.equal((await send(env, raw)).status, 400, raw);
  assert.equal((await rows(env)).length, 0);
  assert.equal(asked.length, 0, 'checked before asking Cloudflare');
});

test('takes the longest message in any language', async () => {
  const env = fresh();
  assert.equal((await send(env, { ...good, text: 'x'.repeat(LIMITS.longest) })).status, 201);
  assert.equal((await send(env, { ...good, text: 'ש'.repeat(LIMITS.longest) })).status, 201);
  assert.equal((await send(env, { ...good, text: '🦖'.repeat(LIMITS.longest / 2) })).status, 201);
});

test('only keeps a version that looks like one', async () => {
  const env = fresh();
  for (const version of ['1.1.0', '1.1', 'x', '<b>1.1</b>', '1.1.0; DROP TABLE messages', undefined, 7]) await send(env, { ...good, version }, { ip: String(version) });
  assert.deepEqual((await rows(env)).map(row => row.version), ['1.1.0', '1.1', null, null, null, null, null]);
});

test('needs a person', async () => {
  const env = fresh();
  for (const token of ['robot', '', undefined, 7, 'x'.repeat(2049)]) assert.equal((await send(env, { ...good, token })).status, 403);
  assert.equal((await send(env, { ...good, token: 'down' })).status, 500, 'when the check cannot be reached, nothing gets in');
  assert.equal((await rows(env)).length, 0);
});

test('only works from the website itself', async () => {
  const env = fresh();
  for (const Origin of ['https://elsewhere.example', 'null', null, SITE + '.evil.example']) assert.equal((await send(env, good, { headers: { Origin } })).status, 403);
  assert.equal((await send(env, good, { headers: { 'Content-Type': 'text/plain' } })).status, 415);
  assert.equal((await send(env, good, { headers: { 'Content-Length': null } })).status, 413);
  assert.equal((await send(env, { ...good, more: 'x'.repeat(LIMITS.body) })).status, 413);
  assert.equal((await send(env, good, { method: 'GET' })).status, 405);
  for (const path of ['/api/list', '/api/messages', '/api/feedback/1', '/api/']) assert.equal((await send(env, good, { path })).status, 404);
  assert.equal((await rows(env)).length, 0);
});

test('limits how much one sender can send, even all at once', async () => {
  const env = fresh();
  const replies = await Promise.all(Array.from({ length: 12 }, () => send(env, good)));
  assert.equal(replies.filter(r => r.status === 201).length, LIMITS.perHour);
  assert.ok(replies.filter(r => r.status !== 201).every(r => r.status === 429 && r.error === 'often'));
  assert.equal((await send(env, good, { ip: '203.0.113.6' })).status, 201, 'others can still send');
  await env.DB.prepare('UPDATE senders SET at = at - 3601').run();
  assert.equal((await send(env, good)).status, 201, 'and the sender again after an hour');
});

test('deleting a message does not free up a place for the sender', async () => {
  const env = fresh();
  for (let i = 0; i < LIMITS.perHour; i++) await send(env, { code: (await send(env, good)).code }, { path: '/api/delete' });
  assert.equal((await rows(env)).length, 0);
  assert.equal((await send(env, good)).status, 429);
});

test('limits how much everyone together can send in a day', async () => {
  const env = fresh();
  for (let i = 0; i < LIMITS.perDay; i++) assert.equal((await send(env, good, { ip: `198.51.${i >> 8}.${i & 255}` })).status, 201);
  const reply = await send(env, good, { ip: '192.0.2.1' });
  assert.deepEqual([reply.status, reply.error], [503, 'full']);
  await env.DB.prepare("UPDATE messages SET day = date(day, '-1 day')").run();
  assert.equal((await send(env, good, { ip: '192.0.2.1' })).status, 201, 'the next day it works again');
});

test('deletes only the message that belongs to the link', async () => {
  const env = fresh(), first = await send(env, good), second = await send(env, { ...good, text: 'Keep me' });
  const [row] = await rows(env);
  for (const code of ['', 'x', undefined, 7, '%', row.delete_code, 'A'.repeat(22), "' OR 1=1 --"]) assert.equal((await send(env, { code }, { path: '/api/delete' })).status, 404);
  assert.equal((await send(env, { code: first.code }, { path: '/api/delete' })).status, 200);
  assert.deepEqual((await rows(env)).map(r => r.text), ['Keep me']);
  assert.equal((await send(env, { code: first.code }, { path: '/api/delete' })).status, 404, 'a second time there is nothing left');
  assert.equal((await send(env, { code: second.code }, { path: '/api/delete' })).status, 200);
});

test('throws away what is too old', async () => {
  const env = fresh();
  const add = (text, day, spam) => env.DB.prepare(`INSERT INTO messages (day, kind, text, delete_code, spam_since) VALUES (date('now', ?), 'idea', ?, ?, date('now', ?))`).bind(day, text, text, spam).run();
  await add('new', '-1 day', null); await add('eleven months', '-11 months', null); await add('twelve months', '-12 months', null);
  await add('new spam', '-40 days', '-29 days'); await add('old spam', '-40 days', '-30 days');
  await send(env, good); await env.DB.prepare('INSERT INTO senders SELECT code, at - 3600 FROM senders').run();
  await worker.scheduled({}, env);
  assert.deepEqual((await rows(env)).map(r => r.text), ['new', 'eleven months', 'new spam', 'Let Womp dance']);
  assert.equal((await rows(env, 'senders')).length, 1);
});

test('cleans the text', () => {
  assert.equal(clean('  a\r\nb\u0000c\td\n\n\n\n\ne\u202ef  '), 'a\nb c d\n\nef');
  assert.equal(clean('<script>alert(1)</script>'), '<script>alert(1)</script>', 'text stays text; pages that show it must escape it');
  assert.equal(clean('hi\u{e0041}\u{e0042}'), 'hi', 'no hidden messages');
});

test('sees one home as one sender', () => {
  assert.equal(home('203.0.113.5'), '203.0.113.5');
  assert.equal(home('2001:db8:1:2:aaaa::1'), '2001:db8:1:2');
  assert.equal(home('2001:0DB8:0001:0002:ffff:1:2:3'), '2001:db8:1:2');
  assert.equal(home('2001:db8::5'), '2001:db8:0:0');
  assert.equal(home('::1'), '0:0:0:0');
});
