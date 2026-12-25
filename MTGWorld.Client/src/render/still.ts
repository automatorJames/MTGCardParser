import * as THREE from 'three'

/**
 * Things that stay where they are put, kept by the square of the land they stand in. There are thousands in the open, and to ask of each
 * in every frame where it is and whether it can be seen takes longer than to draw those that can: here a square is asked, and what is
 * in it only if some of the square is in view or may cast its shadow there. One that is moved after all has to be settled anew.
 */
export class Still {
  readonly group = new THREE.Group()
  private readonly squares = new Map<string, { at: THREE.Group; ball: THREE.Sphere }>()

  // Where each of them is was reckoned as it was put there.
  constructor() { this.group.updateMatrixWorld = () => {} }

  add(square: string, m: THREE.Mesh) {
    let s = this.squares.get(square)
    if (!s) { this.squares.set(square, (s = { at: new THREE.Group(), ball: new THREE.Sphere() })); this.group.add(s.at) }
    settle(m)
    if (m instanceof THREE.InstancedMesh ? !m.boundingSphere : !m.geometry.boundingSphere) (m instanceof THREE.InstancedMesh ? m : m.geometry).computeBoundingSphere()
    const ball = (m instanceof THREE.InstancedMesh ? m.boundingSphere! : m.geometry.boundingSphere!).clone().applyMatrix4(m.matrixWorld)
    if (s.at.children.length) s.ball.union(ball)
    else s.ball.copy(ball)
    s.at.add(m)
  }

  in(square: string): THREE.Mesh[] { return [...(this.squares.get(square)?.at.children ?? [])] as THREE.Mesh[] }
  get names(): string[] { return [...this.squares.keys()] }
  get all(): THREE.Mesh[] { return [...this.squares.keys()].flatMap(s => this.in(s)) }

  /** Takes a square away, and gives back what was in it. */
  take(square: string): THREE.Mesh[] {
    const s = this.squares.get(square), had = this.in(square)
    if (s) { this.group.remove(s.at); this.squares.delete(square) }
    return had
  }

  /** Leaves out the squares that none of these see any of. */
  show(views: readonly THREE.Frustum[]) { for (const { at, ball } of this.squares.values()) at.visible = views.some(v => v.intersectsSphere(ball)) }
}

/** Says where something is that isn't asked in every frame. */
export function settle(m: THREE.Object3D) { m.updateMatrix(); m.matrixWorld.copy(m.matrix) }
