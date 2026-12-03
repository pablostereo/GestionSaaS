// Preparación de fotos en el navegador: se achican antes de subirlas para que viajen livianas.

export const TIPOS_IMAGEN = ['image/jpeg', 'image/png', 'image/webp']
const LADO_MAXIMO = 500                 // px: la foto entra en un cuadrado de 500×500 (sin recortar)
const CALIDAD = 0.85
const TAMANO_MAXIMO = 2 * 1024 * 1024   // mismo límite que la Api

const aBlob = (canvas, tipo) => new Promise((ok) => canvas.toBlob(ok, tipo, CALIDAD))

/**
 * Devuelve la imagen redimensionada (máx. 500×500) en WebP,
 * o en JPEG si el navegador no sabe generar WebP.
 */
export async function prepararImagen(archivo) {
  if (!TIPOS_IMAGEN.includes(archivo.type)) throw new Error('Elegí una imagen JPG, PNG o WebP.')

  let bitmap
  try { bitmap = await createImageBitmap(archivo) }   // respeta la orientación de las fotos del celular
  catch { throw new Error('No se pudo leer la imagen. ¿Está dañada?') }

  const escala = Math.min(1, LADO_MAXIMO / Math.max(bitmap.width, bitmap.height))
  const canvas = document.createElement('canvas')
  canvas.width = Math.max(1, Math.round(bitmap.width * escala))
  canvas.height = Math.max(1, Math.round(bitmap.height * escala))
  const ctx = canvas.getContext('2d')
  ctx.imageSmoothingQuality = 'high'
  ctx.drawImage(bitmap, 0, 0, canvas.width, canvas.height)

  let blob = await aBlob(canvas, 'image/webp')
  if (!blob || blob.type !== 'image/webp') {
    // JPEG no tiene transparencia: se pone fondo blanco para que un PNG transparente no quede negro
    ctx.globalCompositeOperation = 'destination-over'
    ctx.fillStyle = '#fff'
    ctx.fillRect(0, 0, canvas.width, canvas.height)
    blob = await aBlob(canvas, 'image/jpeg')
  }
  bitmap.close?.()

  if (!blob) throw new Error('No se pudo procesar la imagen.')
  if (blob.size > TAMANO_MAXIMO) throw new Error('La imagen sigue superando 2 MB después de achicarla.')
  return blob
}
