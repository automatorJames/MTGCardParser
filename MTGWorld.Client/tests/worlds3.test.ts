import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over three files, which the test runner runs side by side.
test('worlds 21 to 30 are whole', () => checkWorlds(21, 30))
