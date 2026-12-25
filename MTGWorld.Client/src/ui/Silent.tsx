/** Over a table that one can't get up from yet, as the game's server isn't there to hear of it. */
export function Silent({ onLeave }: { onLeave?: () => void }) {
  return <div className="silent" role="alert"><p>The game’s server isn’t answering. What you did here is kept: you get up as soon as it is back.</p>{onLeave ? <button onClick={onLeave}>To the menu</button> : null}</div>
}
