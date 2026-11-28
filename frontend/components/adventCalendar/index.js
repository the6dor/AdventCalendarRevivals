import { useEffect, useRef, useState } from "react";
import { useRouter } from "next/router";
import AuthenticationStore from "../../stores/authentication";
import { claimAdventDay, getAdventCalendar, errorText, getItemThumbnails } from "../../services/advent";
import s from "./adventCalendar.module.css";

const untilText = (iso) => {
  const mins = Math.max(1, Math.round((new Date(iso) - Date.now()) / 60000));
  return mins >= 60 ? `${Math.floor(mins / 60)}h ${mins % 60}m` : `${mins}m`;
};

const Reward = ({ robux, item, thumbs }) => item
  ? <>{thumbs[item.id] ? <img className={s.thumb} src={thumbs[item.id]} alt='' /> : <span className={s.ic} aria-hidden='true'>🎁</span>}<span className={s.name}>{item.name}</span></>
  : <><span className={s.ic} aria-hidden='true'>💰</span><span className={s.rs}>R$ {robux.toLocaleString()}</span></>;

/** Home page advent calendar: shown December 1-25 only. */
const AdventCalendar = () => {
  const router = useRouter();
  const auth = AuthenticationStore.useContainer();
  const asOf = typeof router.query.adventPreview === 'string' ? router.query.adventPreview : undefined;
  const [cal, setCal] = useState(null);
  const [thumbs, setThumbs] = useState({});
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [reveal, setReveal] = useState(null);
  const closeRef = useRef(null);

  const load = () => getAdventCalendar({ asOf }).then(setCal).catch(e => setError(errorText(e)));
  useEffect(() => { if (router.isReady) load(); }, [router.isReady, asOf]);

  useEffect(() => {
    const ids = (cal?.days || []).filter(d => d.item).map(d => d.item.id);
    if (reveal?.item) ids.push(reveal.item.id);
    const missing = [...new Set(ids)].filter(id => !thumbs[id]);
    if (missing.length) getItemThumbnails(missing).then(t => setThumbs(old => ({ ...old, ...t }))).catch(() => { });
  }, [cal, reveal]);

  useEffect(() => {
    if (!reveal) return;
    closeRef.current?.focus();
    const onKey = e => { if (e.key === 'Escape') setReveal(null); };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [reveal]);

  if (!cal || !cal.active) return error && asOf ? <p className={s.note + ' ' + s.err}>{error}</p> : null;

  const claimed = cal.days.filter(d => d.state === 'claimed');
  const robux = claimed.reduce((sum, d) => sum + d.robux, 0);
  const items = claimed.filter(d => d.item).length;
  const today = cal.days[cal.today - 1];

  const open = async () => {
    if (busy || cal.preview) return;
    setBusy(true);
    setError('');
    try {
      const result = await claimAdventDay();
      if (result.robux > 0 && auth.setRobux) auth.setRobux(r => (r || 0) + result.robux);
      setReveal(result);
      await load();
    } catch (e) {
      setError(errorText(e));
    } finally {
      setBusy(false);
    }
  };

  return <section className={s.cal} aria-labelledby='advent-title'>
    <div className={s.head}>
      <h2 id='advent-title'>🎄 Advent Calendar</h2>
      <span className={s.meta}>Open one door a day until Christmas</span>
      <span className={s.totals}>{robux.toLocaleString()} R$ · {items} item{items === 1 ? '' : 's'} collected</span>
    </div>
    {cal.preview && <p className={s.preview}>Staff preview of December {cal.today}. Opening doors is off here; players only see the real day.</p>}
    {today.state === 'claimed' && cal.today < 25 && <p className={s.note}>Today's door is open. The next one unlocks in {untilText(cal.nextDayAt)}.</p>}
    {today.state === 'other' && <p className={s.note}>Today's gift was opened on your other account.</p>}
    {error && <p className={s.note + ' ' + s.err} role='alert'>{error}</p>}
    <div className={s.grid}>
      {cal.days.map(d => {
        const big = d.day === 25 ? ' ' + s.big : '';
        const label = `December ${d.day}: ${{ claimed: 'opened', other: 'opened on your other account', today: 'open today', missed: 'missed', locked: 'locked' }[d.state]}`;
        if (d.state === 'today')
          return <button key={d.day} type='button' className={s.door + ' ' + s.today + big} onClick={open} disabled={busy || cal.preview || !cal.todayReady} aria-label={label}>
            <span className={s.n}>{d.day}</span><span className={s.ic} aria-hidden='true'>🎁</span>{cal.todayReady ? (busy ? 'Opening…' : 'Open!') : 'Soon…'}
          </button>;
        return <div key={d.day} className={s.door + ' ' + s[d.state] + big} aria-label={label} role='img'>
          <span className={s.n}>{d.day}</span>
          {d.state === 'claimed' ? <Reward {...d} thumbs={thumbs} />
            : d.state === 'missed' ? <><span className={s.ic} aria-hidden='true'>💨</span>Missed</>
              : d.state === 'other' ? <><span className={s.ic} aria-hidden='true'>✔</span>Alt</>
                : d.day === 25 ? <><span className={s.ic} aria-hidden='true'>⭐</span>Christmas surprise</>
                  : <span className={s.ic} aria-hidden='true'>❄</span>}
        </div>;
      })}
    </div>

    {reveal && <div className={s.overlay} onClick={e => { if (e.target === e.currentTarget) setReveal(null); }}>
      <div className={s.pop} role='dialog' aria-modal='true' aria-labelledby='advent-reveal'>
        <Reward robux={reveal.robux} item={reveal.item} thumbs={thumbs} />
        <h3 id='advent-reveal'>{reveal.item ? reveal.item.name : `R$ ${reveal.robux.toLocaleString()}`}</h3>
        <p>{reveal.alreadyOwned ? 'You already own this item, so nothing new was added.' : reveal.item ? `Your December ${reveal.day} gift is in your inventory!` : `Your December ${reveal.day} gift!`}</p>
        <button ref={closeRef} type='button' onClick={() => setReveal(null)}>Nice!</button>
      </div>
    </div>}
  </section>;
};

export default AdventCalendar;
