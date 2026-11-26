// Dev-only helpers (aspect switcher, autoplay toggle). Unity: a debug overlay / Game view resolution presets.
export const ASPECTS = { '9:20': 9 / 20, '9:16': 9 / 16, '9:21': 9 / 21, free: null };

export function mountDevBar(bar, stage, { autoplay }) {
  const stageEl = document.getElementById('stage');
  const apply = (name) => {
    const v = ASPECTS[name];
    if (v) { stageEl.classList.remove('free'); stageEl.style.setProperty('--ar', String(v)); } else stageEl.classList.add('free');
    for (const b of bar.querySelectorAll('button[data-a]')) b.classList.toggle('on', b.dataset.a === name);
    try { localStorage.setItem('fr.aspect', name); } catch (e) { /* ignore */ }
  };
  bar.innerHTML = '<span>aspect:</span>';
  for (const name of Object.keys(ASPECTS)) {
    const b = document.createElement('button'); b.textContent = name; b.dataset.a = name; b.onclick = () => apply(name); bar.appendChild(b);
  }
  const ap = document.createElement('button'); ap.textContent = autoplay ? 'autoplay: ON' : 'autoplay: off';
  ap.onclick = () => { const u = new URL(location.href); if (autoplay) u.searchParams.delete('autoplay'); else u.searchParams.set('autoplay', '1'); location.href = u.toString(); };
  bar.appendChild(ap);
  let start = new URL(location.href).searchParams.get('aspect');
  try { start = start || localStorage.getItem('fr.aspect'); } catch (e) { /* ignore */ }
  apply(ASPECTS[start] !== undefined ? start : '9:20');
}
