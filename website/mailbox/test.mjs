// Tests the mailbox without Cloudflare: node --test mailbox/test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import worker, { LIMITS, clean, senders } from './worker.js';
import { looksPrivate } from '../public/private.js';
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
let codes = 0;
const newCode = () => `code-${String(++codes).padStart(17, '0')}`;
async function send(env, letter, { path = '/api/feedback', ip = '203.0.113.5', method = 'POST', headers = {} } = {}) {
  if (path === '/api/feedback' && typeof letter === 'object') letter = { code: newCode(), ...letter };
  const body = typeof letter === 'string' ? letter : JSON.stringify(letter);
  const all = { Origin: SITE, 'Content-Type': 'application/json', 'Content-Length': String(Buffer.byteLength(body)), 'CF-Connecting-IP': ip, ...headers };
  for (const name of Object.keys(all)) if (all[name] === null) delete all[name];
  const reply = await worker.fetch(new Request(SITE + path, { method, headers: all, body: method === 'GET' ? undefined : body }), env);
  return { code: letter.code, status: reply.status, ...(await reply.json()) };
}
const rows = async (env, table = 'messages') => (await env.DB.prepare(`SELECT * FROM ${table}`).all()).results;

test('stores a message, and nothing about its sender', async () => {
  const env = fresh(), reply = await send(env, good);
  assert.equal(reply.status, 201);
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
    { text: 'x'.repeat(LIMITS.longest + 1) }, { text: '\u200b\u202e\u2066  ' },
    { text: '\u{1f44d}\u{1f44d}' }, { text: '\u3164\u2800\ufe0f\u{e0101}\u115f' }, { code: 'short' }, { code: 7 }, { code: 'x'.repeat(23) }]) {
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
  assert.equal(clean('a\ufe01\u{e0120}b\u200c\u200d\u2062c\ue000\u2800\u3164d\ud800'), 'abcd');
  assert.equal(clean('a  b\u00a0\u2003c \n\t d'), 'a b c\nd', 'nothing hides in the spaces');
  for (const text of ['\u2764\ufe0f', '1\ufe0f\u20e3', '\u{1f469}\u{1f3fd}\u200d\u{1f680}', '\u{1f3f3}\ufe0f\u200d\u{1f308}', '\u{1f1ee}\u{1f1f1}', '\u05e9\u05dc\u05d5\u05dd, \u0645\u0631\u062d\u0628\u0627!']) assert.equal(clean(text), text);
  assert.equal(clean('\u{1f44d}\ufe0f\ufe0f\u200d\u200d'), '\u{1f44d}\ufe0f');
});

test('sees one home as one sender', () => {
  const names = address => senders(address).map(([name]) => name);
  assert.deepEqual(names('203.0.113.5'), ['203.0.113.5']);
  assert.deepEqual(names('2001:db8:1:1234:aaaa::1'), ['2001:db8:1:12xx', '2001:db8:1']);
  assert.deepEqual(names('2001:0DB8:0001:12ff:ffff:1:2:3'), ['2001:db8:1:12xx', '2001:db8:1']);
  assert.deepEqual(names('2001:db8::5'), ['2001:db8:0:0xx', '2001:db8:0']);
  assert.deepEqual(names('::1'), ['0:0:0:0xx', '0:0:0']);
});

test('limits one home with many addresses', async () => {
  const env = fresh(), count = async make => { let n = 0; for (let i = 0; i < 20; i++) if ((await send(env, good, { ip: make(i) })).status === 201) n++; return n; };
  assert.equal(await count(i => `2001:db8:1:12${i + 10}::1`), LIMITS.perHour, 'many addresses of one home');
  assert.equal(await count(i => `2001:db8:1:${i + 20}00::1`), LIMITS.perBlock - LIMITS.perHour, 'and the whole block');
  assert.equal(await count(i => `2001:db8:2:${i}::1`), LIMITS.perHour, 'another home can still send');
  assert.ok(LIMITS.perBlock * 24 < LIMITS.perDay, 'one home alone never fills the day');
  assert.ok((await rows(env, 'senders')).every(row => row.at % 600 === 0), 'no exact time of sending');
});

test('takes back what may have arrived', async () => {
  const env = fresh(), code = newCode();
  await send(env, { ...good, code });
  assert.equal((await send(env, { ...good, code })).status, 500, 'the same code never stores a second message');
  assert.equal((await send(env, { code }, { path: '/api/delete' })).status, 200);
  assert.equal((await send(env, good)).status, 201);
  assert.equal((await rows(env)).length, 1);
});

test('notices private details, and lets problem reports through', () => {
  for (const text of ['write me at a.b@mail.example', 'me(at)example.com', 'me [at] example.com', 'call 054-123 4567', '054 - 123 - 4567', '054\u2013123\u20134567', '+972 54 1234567', '(02) 1234-5678',
    '555.123.4567', '01.23.45.67.89', '12.34.56.78', '9123 4567', '91234567', '\u0660\u0665\u0664\u0661\u0662\u0663\u0664\u0665\u0666\u0667', '054\u200b1234567', 'Windows 10.0.26100.4652, call 0541234567']) assert.ok(looksPrivate(text), text);
  for (const text of ['my score was 1204500 at 128 BPM', 'version 1.1.0, Windows 11 24H2, 1920x1080', 'GTX 1060, 16 GB, 60 fps, 2027-01-01', 'Windows 10.0.26100.4652.', 'driver 32.0.15.6094', 'build 26100.4652',
    '2027-01-01 14:30', '01/02/2027 at 14:30', '120 130 140 bpm', 'I scored 1,234,567 and then 2,345,678', 'look @ the moon']) assert.ok(!looksPrivate(text), text);
});
