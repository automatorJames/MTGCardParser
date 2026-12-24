import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over six files, which the test runner runs side by side.
test('worlds 26 to 30 are whole', () => checkWorlds(26, 30))
