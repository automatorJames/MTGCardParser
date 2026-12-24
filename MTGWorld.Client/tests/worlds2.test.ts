import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over six files, which the test runner runs side by side.
test('worlds 6 to 10 are whole', () => checkWorlds(6, 10))
