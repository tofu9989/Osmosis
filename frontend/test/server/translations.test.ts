import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { expect, it } from 'vitest'
import th from '../../app/locales/th'
import { auditActionLabels } from '../../app/utils/auditActions'
import { permissionLabels } from '../../app/utils/permissions'

const appDir = join(import.meta.dirname, '../../app')
const text = String.raw`'((?:[^'\\]|\\.)+)'`
const patterns = [
  new RegExp(String.raw`\bt\((?:[^()'"]*\? )?${text}(?: : ${text})?`, 'g'),
  new RegExp(String.raw`\b(?:label|title): ${text}`, 'g'),
]

it('every interface text has a Thai translation', () => {
  const texts = new Set([...Object.values(auditActionLabels), ...Object.values(permissionLabels)])
  for (const file of readdirSync(appDir, { recursive: true }).map(String).filter(name => /\.(vue|ts)$/.test(name))) {
    const source = readFileSync(join(appDir, file), 'utf8')
    for (const match of patterns.flatMap(pattern => [...source.matchAll(pattern)])) {
      match.slice(1).filter(Boolean).forEach(key => texts.add(key!.replaceAll('\\\'', '\'')))
    }
  }

  expect(texts.size).toBeGreaterThan(80)
  expect([...texts].filter(key => !(key in th))).toEqual([])
})
