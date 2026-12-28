// From the repository root with sharp 0.35.5 installed, run node scripts/icons.cjs.
const sharp = require('sharp')
const fs = require('node:fs')
const art = fs.readFileSync('assets/lensbridge.svg')
async function render() {
  const sizes = [16,20,24,32,40,48,64,96,128,256]
  const header = Buffer.alloc(6 + sizes.length * 16)
  header.writeUInt16LE(1, 2)
  header.writeUInt16LE(sizes.length, 4)
  const chunks = [header]
  let position = header.length
  for (const [index, size] of sizes.entries()) {
    const png = await sharp(art).resize(size).png().toBuffer()
    const entry = 6 + 16 * index
    header[entry] = header[entry+1] = size % 256
    header.writeUInt16LE(1, entry+4)
    header.writeUInt16LE(32, entry+6)
    header.writeUInt32LE(png.length, entry+8)
    header.writeUInt32LE(position, entry+12)
    chunks.push(png)
    position += png.length
    if (size === 128) fs.writeFileSync('assets/lensbridge.png', png)
  }
  fs.writeFileSync('assets/LensBridge.ico', Buffer.concat(chunks))
}
render().catch(error => { console.error(error); process.exitCode = 1 })
