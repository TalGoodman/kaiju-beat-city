// The feedback form. Nothing is sent until the player presses Send.
{
  const $ = id => document.getElementById(id);
  const form = $('form'), text = $('text');
  const asked = new URLSearchParams(location.search).get('v') || '';
  const version = /^\d{1,3}(\.\d{1,3}){1,2}$/.test(asked) ? asked : null;
  const TROUBLE = {
    kind: 'Please choose Problem, Idea or Praise first.',
    text: 'Please write a few words, 1,000 characters at most.',
    private: 'Is there an email address or a phone number in your message? Please take it out. If it\'s something else, press Send again.',
    wait: 'The check that you\'re human isn\'t finished. If there\'s a box to tick above, tick it. Then press Send again.',
    check: 'The check that you\'re human couldn\'t start. An ad blocker may be stopping it.',
    person: 'The check that you\'re human didn\'t work. Please try once more.',
    often: 'You\'ve sent several messages already. Please wait an hour.',
    full: 'The mailbox is full for today. Please come back tomorrow.',
    other: 'That didn\'t work, and your message wasn\'t sent. It\'s still here, so you can try again.',
  };
  // An email address, or nine or more digits that are written like a phone number.
  const PRIVATE = /[^\s@]+@[^\s@]+\.[^\s@]{2,}|\+?\d(?:[\s().\/-]{0,2}\d){8,}/;
  let check, widget, token, confirmed, busy = false;

  if (version) $('version').textContent = version;
  const show = name => { for (const part of ['form', 'thanks', 'remove']) $(part).hidden = part !== name; document.body.classList.toggle('heard', name === 'thanks'); if (name !== 'form') { $(name).focus({ preventScroll: true }); scrollTo(0, 0); } };
  const trouble = name => { $('trouble').textContent = name ? TROUBLE[name] || TROUBLE.other : ''; };
  const count = () => { $('count').textContent = `${text.value.length.toLocaleString('en')} of 1,000`; };

  async function post(path, body) {
    try {
      const reply = await fetch(path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
      return { ok: reply.ok, ...(await reply.json()) };
    } catch { return { ok: false, error: 'other' }; }
  }

  // Cloudflare's check is only loaded once somebody starts to fill in the form.
  function startCheck() {
    return check ??= (async () => {
      const { sitekey } = await (await fetch('/api/check')).json();
      await new Promise((done, failed) => {
        const script = document.createElement('script');
        script.src = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';
        script.onload = done; script.onerror = failed;
        document.head.append(script);
      });
      widget = turnstile.render('#person', {
        sitekey, action: 'feedback', theme: 'dark', size: 'flexible',
        callback: given => { token = given; if ($('trouble').textContent === TROUBLE.wait) trouble(); },
        'expired-callback': () => { token = null; },
        'error-callback': () => { token = null; trouble('check'); },
      });
    })().catch(() => { check = null; trouble('check'); });
  }

  form.addEventListener('input', () => { trouble(); count(); startCheck(); });
  form.addEventListener('submit', async event => {
    event.preventDefault();
    if (busy) return;
    const kind = new FormData(form).get('kind');
    if (!kind) { trouble('kind'); return form.elements.kind[0].focus(); }
    if (text.value.trim().length < 3) { trouble('text'); return text.focus(); }
    if (PRIVATE.test(text.value) && confirmed !== text.value) { confirmed = text.value; trouble('private'); return text.focus(); }
    if (!token) { trouble('wait'); return startCheck(); }
    busy = $('send').disabled = true; $('send').textContent = 'Sending';
    const reply = await post('/api/feedback', { kind, text: text.value, version, token });
    busy = $('send').disabled = false; $('send').textContent = 'Send';
    // Each check counts for one message only.
    token = null; turnstile.reset(widget);
    if (!reply.ok) return trouble(reply.error);
    $('link').value = `${location.origin}/feedback#delete=${reply.code}`;
    form.reset(); count(); show('thanks');
  });

  $('again').addEventListener('click', () => { show('form'); text.focus(); });
  $('link').addEventListener('focus', () => $('link').select());
  $('copy').addEventListener('click', async () => {
    try { await navigator.clipboard.writeText($('link').value); $('copy').textContent = 'Copied'; } catch { $('link').focus(); }
    setTimeout(() => { $('copy').textContent = 'Copy'; }, 2000);
  });

  $('delete').addEventListener('click', async () => {
    $('delete').disabled = true;
    const reply = await post('/api/delete', { code: location.hash.slice('#delete='.length) });
    $('removed').textContent = reply.ok ? 'It\'s off the list for good.' : reply.error === 'gone' ? 'There is no message for this link. It may be deleted already.' : 'That didn\'t work. Please try again.';
    if (!reply.ok && reply.error !== 'gone') { $('delete').disabled = false; return; }
    $('delete').hidden = $('warning').hidden = true;
    $('question').textContent = reply.ok ? 'Message deleted' : 'Nothing to delete';
  });
  const look = () => { if (location.hash.startsWith('#delete=')) show('remove'); };
  addEventListener('hashchange', () => location.reload());
  look(); count();
}
