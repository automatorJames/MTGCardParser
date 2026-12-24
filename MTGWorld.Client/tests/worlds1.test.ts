import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over six files, which the test runner runs side by side.
test('worlds 1 to 5 are whole', () => checkWorlds(1, 5))
