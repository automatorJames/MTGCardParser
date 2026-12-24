import { test } from 'node:test'
import { checkWorlds } from './worlds.ts'

// Split over three files, which the test runner runs side by side.
test('worlds 1 to 10 are whole', () => checkWorlds(1, 10))
