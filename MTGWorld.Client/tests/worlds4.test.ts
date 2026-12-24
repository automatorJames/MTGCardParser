import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over six files, which the test runner runs side by side.
test('worlds 16 to 20 are whole', () => checkWorlds(16, 20))
