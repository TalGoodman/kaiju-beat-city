// The feedback form. Nothing is sent until the player presses Send.
import { looksPrivate } from './private.js';

const $ = id => document.getElementById(id);
const form = $('form'), text = $('text'), send = $('send');
const asked = new URLSearchParams(location.search).get('v') || '';
const version = /^\d{1,3}(\.\d{1,3}){1,2}$/.test(asked) ? asked : null;
const SHORTEST = 3, LONGEST = 1000, DRAFT = 'feedback-draft';
const TROUBLE = {
  kind: 'Please choose Problem, Idea or Praise first.',
  text: 'Please write a few words, 1,000 characters at most.',
  long: 'Your message is too long. Please shorten it to 1,000 characters.',
  private: 'Is there an email address or a phone number in your message? Please take it out. If it\'s something else, press Send again.',
  wait: 'The check that you\'re human isn\'t finished. If there\'s a box to tick above, tick it. Then press Send again.',
  check: 'The check that you\'re human couldn\'t start. An ad blocker may be stopping it. Switch it off for this page, then press Send again.',
  person: 'The check that you\'re human didn\'t work. Please try once more.',
  often: 'You\'ve sent several messages already. Please wait an hour.',
  full: 'The mailbox is full for today. Please come back tomorrow.',
  down: 'The mailbox isn\'t working right now. Your message is still here, so please try again later.',
  lost: 'No answer came back, so we don\'t know if your message arrived. It\'s still here. Press Send again: it won\'t arrive twice.',
  other: 'That didn\'t work. Your message is still here, so you can try again.',
};
let check, widget, token, broken, confirmed, unsure, shown, busy = false;

if (version) $('version').textContent = version;

const kind = () => new FormData(form).get('kind');
const count = () => {
  $('count').textContent = `${text.value.length.toLocaleString('en')} of 1,000`;
  $('count').classList.toggle('over', text.value.length > LONGEST);
};
/** The same text isn't written twice, because a screen reader would read it out again. */
function trouble(name) {
  shown = name;
  const words = name ? TROUBLE[name] || TROUBLE.other : '';
  if ($('trouble').textContent !== words) $('trouble').textContent = words;
}
/** Is the red text about the check for humans? Then it stays until the check works. */
const aboutCheck = () => shown === 'wait' || (broken && ['check', 'down'].includes(shown));
function show(name) {
  for (const part of ['form', 'thanks', 'remove']) $(part).hidden = part !== name;
  document.body.classList.toggle('heard', name === 'thanks');
  trouble();
  if (name !== 'form') { $(name).focus({ preventScroll: true }); scrollTo(0, 0); }
}
/** A button that is switched off would lose the focus, so this only says that it's working. */
function work(on) {
  busy = on;
  send.textContent = on ? 'Sending' : 'Send';
  for (const button of [send, $('delete')]) button.setAttribute('aria-disabled', on);
}

// A half-written message survives a reload. It stays in this browser tab and is gone once it's sent.
function keep() { try { sessionStorage.setItem(DRAFT, JSON.stringify({ kind: kind(), text: text.value, unsure })); } catch { /* Then it isn't kept. */ } }
function forget() { try { sessionStorage.removeItem(DRAFT); } catch { /* There was nothing to keep it in. */ } }
function restore() {
  try {
    const draft = JSON.parse(sessionStorage.getItem(DRAFT));
    if (!draft) return;
    text.value = draft.text; unsure = draft.unsure;
    for (const one of form.elements.kind) one.checked = one.value === draft.kind;
    startCheck();
  } catch { /* No draft. */ }
}

/** The mailbox's answer. The error is "lost" if none came back, and "down" if it wasn't the mailbox that answered. */
async function ask(path, body) {
  let reply;
  try {
    const letter = body && { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) };
    reply = await fetch(path, { ...letter, signal: AbortSignal.timeout(20000) });
  } catch { return { ok: false, error: 'lost' }; }
  try { return { ok: reply.ok, ...(await reply.json()) }; } catch { return { ok: false, error: reply.ok ? 'lost' : 'down' }; }
}

// Cloudflare's check is only loaded once somebody starts to fill in the form.
function startCheck() {
  return check ??= (async () => {
    const { ok, sitekey } = await ask('/api/check');
    if (!ok) return 'down';
    if (!window.turnstile) await new Promise((done, failed) => {
      const script = document.createElement('script');
      script.src = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';
      script.onload = done; script.onerror = failed;
      document.head.append(script);
    });
    widget = turnstile.render('#person', {
      sitekey, action: 'feedback', theme: 'dark', size: $('person').clientWidth < 300 ? 'compact' : 'flexible',
      callback: given => { token = given; if (aboutCheck()) trouble(); broken = false; },
      'expired-callback': () => { token = null; },
      'error-callback': () => { token = null; broken = true; trouble('check'); return true; },
    });
  })().catch(() => 'check').then(problem => { if (problem) { check = null; broken = true; trouble(problem); } });
}

form.addEventListener('input', () => {
  // After a failure, only Send tries again, not every letter.
  if (!broken) startCheck();
  if (!aboutCheck()) trouble();
  count(); keep();
});
form.addEventListener('submit', async event => {
  event.preventDefault();
  if (busy) return;
  if (!kind()) { trouble('kind'); return form.elements.kind[0].focus(); }
  if (text.value.length > LONGEST) { trouble('long'); return text.focus(); }
  if ([...text.value.replace(/\s/g, '')].length < SHORTEST) { trouble('text'); return text.focus(); }
  if (confirmed !== text.value && looksPrivate(text.value)) { confirmed = text.value; trouble('private'); return text.focus(); }
  if (!token) {
    trouble('wait');
    if (check && broken) turnstile.reset(widget);
    broken = false;
    return startCheck();
  }
  work(true);
  // The page makes the code for the delete link itself. So if an answer gets lost, it can first take back
  // what may have arrived, and then send the message again.
  const code = btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(16)))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=/g, '');
  let reply = unsure ? await ask('/api/delete', { code: unsure }) : { ok: true };
  if (reply.ok || reply.error === 'gone') {
    reply = await ask('/api/feedback', { kind: kind(), text: text.value, version, token, code });
    unsure = ['lost', 'broken'].includes(reply.error) ? code : null;
    // Each check counts for one message only.
    token = null; turnstile.reset(widget);
  }
  work(false);
  if (!reply.ok) { keep(); return trouble(reply.error); }
  $('link').value = `${location.origin}/feedback#delete=${code}`;
  form.reset(); confirmed = null; count(); forget(); show('thanks');
});

$('again').addEventListener('click', () => { show('form'); text.focus(); });
$('link').addEventListener('focus', () => $('link').select());
$('copy').addEventListener('click', async () => {
  try { await navigator.clipboard.writeText($('link').value); $('copy').textContent = 'Copied'; } catch { $('link').focus(); }
  setTimeout(() => { $('copy').textContent = 'Copy'; }, 2000);
});

$('delete').addEventListener('click', async () => {
  if (busy) return;
  work(true); $('removed').textContent = '';
  const reply = await ask('/api/delete', { code: location.hash.slice('#delete='.length) });
  work(false);
  $('removed').textContent = reply.ok ? 'It\'s off the list for good.' : reply.error === 'gone' ? 'There is no message for this link. It may be deleted already.' : 'That didn\'t work. Please try again.';
  if (!reply.ok && reply.error !== 'gone') return;
  $('delete').hidden = $('warning').hidden = true;
  $('question').textContent = reply.ok ? 'Message deleted' : 'Nothing to delete';
  $('question').focus();
});
addEventListener('hashchange', () => location.reload());
addEventListener('pageshow', count);
if (location.hash.startsWith('#delete=')) show('remove'); else { show('form'); restore(); }
count();
