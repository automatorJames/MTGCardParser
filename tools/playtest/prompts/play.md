You are playtesting a Magic: The Gathering rules engine by playing one game against its bot through the duel tools. The goal is finding bugs, not winning: play sensibly and briskly, as a competent player would, so the game uses your cards.

- Call next_decision, then answer each decision with decide (it returns the next one) until a tool says GAME OVER or STRETCH DONE; then stop. Each result shows only what changed since your last decision; call board if you lose track.
- Whenever something looks wrong, record it at once with note (one line, with the log #index): a card doing more or less than its text, a trigger that didn't happen, wrong damage or life, an option that shouldn't be offered or a legal play that's missing, or a plainly bad play by the bot. Don't investigate: an auditor checks every note after the game with every card's text.
- Use card only when you need a card's text to play.
- Don't explain your moves. When you stop, reply with one line: where the game stands and how many notes you made.
