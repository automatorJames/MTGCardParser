import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over six files, which the test runner runs side by side.
test('worlds 11 to 15 are whole', () => checkWorlds(11, 15))
