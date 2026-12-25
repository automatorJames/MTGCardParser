import * as THREE from 'three'
import { loadPool } from '@duel/decks/pool'
import { cloth, orbPicture } from '../../art/paintings.ts'
import { PICTURE } from '../../art/pieces/gallery.ts'
import { pixels } from '../../cards/PixelCard.tsx'
import { PAINTINGS } from '../../world/paintings/canvas.ts'
import { shining } from '../three.ts'
import { FurnishedRoom } from './furnished.ts'
import { type InsideKind, pixelated } from './inside.ts'

/** The gallery: three pictures, each the painting of its card, and under a cloth while its set isn't out. The nearer one stands, the more it stirs. */
export const gallery: InsideKind = {
  plan: 'gallery',
  make: (area, skins) => new FurnishedRoom(area, skins, {
    more(kit) {
      const { w, h, up } = PICTURE, sheet = kit.keep(new THREE.PlaneGeometry(w, h, 12, 8)), hung: { mesh: THREE.Mesh; still: Float32Array; near: number; x: number; covered: boolean }[] = []
      for (const s of area.sites) {
        if (s.piece !== 'painting') continue
        const p = PAINTINGS[s.which!], covered = s.name !== p.card, geometry = kit.keep(sheet.clone()), mat = kit.keep(shining(new THREE.MeshLambertMaterial({ map: kit.keep(pixelated(covered ? cloth() : orbPicture())), alphaTest: 0.4, emissive: 0xffffff, emissiveIntensity: covered ? 0 : 0.28 }), 0.1))
        mat.emissiveMap = mat.map
        const mesh = new THREE.Mesh(geometry, mat)
        mesh.position.set(s.x, up + h / 2, s.y + (covered ? 0.24 : 0.1))
        if (covered) mesh.scale.set(1.2, 1.2, 1)
        mesh.userData.site = s
        kit.built.push(mesh)
        kit.group.add(mesh)
        hung.push({ mesh, still: Float32Array.from(geometry.attributes.position.array), near: 0, x: s.x, covered })
        if (!covered) void loadPool().then(pool => {
          const card = pool.byName.get(p.card)
          if (card?.art) new THREE.TextureLoader().load(`/assets/${pixels(card.art)}`, t => { t.magFilter = t.minFilter = THREE.NearestFilter; t.generateMipmaps = false; t.colorSpace = THREE.SRGBColorSpace; mat.map = mat.emissiveMap = kit.keep(t); mat.needsUpdate = true })
        }).catch(() => {})
      }
      return (sim, clock, dt) => {
        // The paint gives a little, like water, when somebody stands before it.
        for (const o of hung) {
          const close = !o.covered && Math.hypot(sim.player.x - o.x, sim.player.y - 2) < 1.6 ? 1 : 0, at = o.mesh.geometry.attributes.position
          o.near += (close - o.near) * (1 - Math.exp(-dt * 4))
          for (let i = 0; i < at.count; i++) { const x = o.still[i * 3], y = o.still[i * 3 + 1], edge = (1 - (Math.abs(x) * 2 / w) ** 4) * (1 - (Math.abs(y) * 2 / h) ** 4); at.setZ(i, Math.sin(Math.hypot(x, y) * 7 - clock * 5) * 0.085 * o.near * edge) }
          at.needsUpdate = true
          if (o.near > 0.02) o.mesh.geometry.computeVertexNormals()
        }
      }
    },
  }),
}
