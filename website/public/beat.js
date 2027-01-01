// The little "hit the beat" toy. The rules are the game's: within 120 ms counts as on the beat.
{
  const GAP = 0.6, CLOSE = 0.12, PATIENCE = 12;
  const $ = id => document.getElementById(id);
  const still = matchMedia('(prefers-reduced-motion: reduce)');
  let audio, start, planned, hitBeat, lastPress, combo = 0, playing = false;

  const say = (text, count = '') => { $('result').textContent = text; $('combo').textContent = count; };
  // What is heard now left the computer a moment ago.
  const now = () => audio.currentTime - (audio.outputLatency || 0) - start;

  function thump(at) {
    if (!$('sound').checked) return;
    const drum = audio.createOscillator(), level = audio.createGain();
    drum.frequency.setValueAtTime(130, at);
    drum.frequency.exponentialRampToValueAtTime(44, at + 0.12);
    level.gain.setValueAtTime(0.5, at);
    level.gain.exponentialRampToValueAtTime(0.001, at + 0.3);
    drum.connect(level).connect(audio.destination);
    drum.start(at);
    drum.stop(at + 0.32);
  }

  function begin() {
    audio ??= new AudioContext();
    audio.resume();
    start = audio.currentTime + 0.1;
    planned = 1; hitBeat = 0; lastPress = 0; combo = 0; playing = true;
    say('Here it comes');
    requestAnimationFrame(frame);
  }

  function end() {
    playing = false;
    $('left').style.visibility = $('right').style.visibility = 'hidden';
    $('cone').removeAttribute('transform');
    say('Press the loudspeaker to play again');
  }

  function frame() {
    if (!playing) return;
    const time = now();
    while (planned * GAP < time + 0.25) {
      if (planned * GAP > time) thump(start + planned * GAP);
      planned++;
    }
    const part = Math.max(0, time / GAP) % 1;
    for (const [id, side] of [['left', -1], ['right', 1]]) {
      $(id).style.visibility = 'visible';
      $(id).style.left = 50 + side * (1 - part) * 46 + '%';
    }
    if (!still.matches) $('cone').setAttribute('transform', `scale(${1 + 0.09 * Math.exp(-part * 7)})`);
    if (time / GAP - lastPress > PATIENCE) end(); else requestAnimationFrame(frame);
  }

  function press() {
    if (!playing) return begin();
    const time = now(), beat = Math.max(1, Math.round(time / GAP)), off = time - beat * GAP;
    lastPress = time / GAP;
    if (beat === hitBeat) return;
    if (Math.abs(off) <= CLOSE) { hitBeat = beat; combo++; say('On the beat!', `${combo} combo`); }
    else { combo = 0; say(off < 0 ? 'Too early' : 'Too late', 'Combo lost'); }
  }

  const speaker = $('speaker');
  speaker.addEventListener('pointerdown', event => { if (event.button === 0) press(); });
  speaker.addEventListener('keydown', event => {
    if (event.key !== ' ' && event.key !== 'Enter') return;
    event.preventDefault();
    if (!event.repeat) press();
  });
  speaker.addEventListener('keyup', event => { if (event.key === ' ') event.preventDefault(); });
}
