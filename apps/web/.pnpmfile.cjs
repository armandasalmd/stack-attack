// pnpm hook: adjusts dependency manifests while pnpm resolves them (https://pnpm.io/pnpmfile).
//
// openapi-typescript (`task gen`) builds its output with TypeScript's JS compiler API
// (`ts.factory`), which TypeScript 7, the native port this app compiles with, no longer ships.
// Its TypeScript is a peer dependency, so pnpm would hand it the app's TypeScript 7. Turn the peer
// into its own pinned TypeScript 5 dependency instead. Remove this once openapi-typescript
// supports TypeScript 7.
module.exports = {
  hooks: {
    readPackage(pkg) {
      if (pkg.name === 'openapi-typescript') {
        delete pkg.peerDependencies?.typescript
        pkg.dependencies = { ...pkg.dependencies, typescript: '5.9.3' }
      }
      return pkg
    },
  },
}
