import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over six files, which the test runner runs side by side.
test('worlds 21 to 25 are whole', () => checkWorlds(21, 25))
