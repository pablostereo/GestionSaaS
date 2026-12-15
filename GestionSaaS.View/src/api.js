// Conexión con GestionSaaS.Api + manejo de la sesión (token JWT)

const CLAVE_SESION = 'gestionsaas.sesion'

function leerSesion() {
  try {
    const s = JSON.parse(localStorage.getItem(CLAVE_SESION))
    return s && new Date(s.expira) > new Date() ? s : null
  } catch { return null }
}

let sesion = leerSesion()
let alExpirar = () => {}

export const obtenerSesion = () => sesion
export const alExpirarSesion = (fn) => { alExpirar = fn }

export function guardarSesion(s) {
  sesion = s
  try { localStorage.setItem(CLAVE_SESION, JSON.stringify(s)) } catch { /* sin storage */ }
}

export function cerrarSesion() {
  sesion = null
  try { localStorage.removeItem(CLAVE_SESION) } catch { /* sin storage */ }
}

async function pedir(metodo, url, cuerpo) {
  // FormData (archivos): el navegador arma el Content-Type multipart con su "boundary"
  const esFormulario = cuerpo instanceof FormData
  const headers = esFormulario ? {} : { 'Content-Type': 'application/json' }
  if (sesion) headers.Authorization = `Bearer ${sesion.token}`

  let res
  try {
    res = await fetch(`/api${url}`, {
      method: metodo, headers,
      body: !cuerpo ? undefined : esFormulario ? cuerpo : JSON.stringify(cuerpo)
    })
  } catch {
    throw new Error('No se pudo conectar con la Api. ¿Está corriendo GestionSaaS.Api?')
  }

  if (res.status === 204) return null
  const datos = await res.json().catch(() => null)

  if (res.status === 401 && sesion) {
    cerrarSesion()
    alExpirar(datos?.title || 'La sesión expiró. Ingresá nuevamente.')
  }
  if (res.status === 403) throw new Error('No tenés permiso para esta acción.')
  if (!res.ok) {
    // status: 409 = duplicado u otro usuario modificó el registro (conviene recargar los datos)
    const error = new Error(datos?.title || `Error ${res.status}`)
    error.status = res.status
    throw error
  }
  return datos
}

const qs = (params) => {
  const p = Object.entries(params).filter(([, v]) => v !== '' && v != null && v !== false)
  return p.length ? '?' + new URLSearchParams(p).toString() : ''
}

export const api = {
  // Autenticación
  login: (email, contrasena) => pedir('POST', '/auth/login', { email, contrasena }),

  // Administrador
  clientes: () => pedir('GET', '/clientes'),
  crearCliente: (c) => pedir('POST', '/clientes', c),
  actualizarCliente: (id, c) => pedir('PUT', `/clientes/${id}`, c),
  cambiarEstadoCliente: (id, activo) => pedir('PUT', `/clientes/${id}/activo?valor=${activo}`),
  restablecerContrasena: (id, contrasena) => pedir('PUT', `/clientes/${id}/contrasena`, { contrasena }),

  // Cliente
  productos: (filtros = {}) => pedir('GET', `/productos${qs(filtros)}`),
  crearProducto: (p) => pedir('POST', '/productos', p),
  actualizarProducto: (id, p) => pedir('PUT', `/productos/${id}`, p),
  ajustarStock: (id, a) => pedir('POST', `/productos/${id}/ajuste-stock`, a),
  eliminarProducto: (id) => pedir('DELETE', `/productos/${id}`),
  subirImagenProducto: (id, imagen) => {
    const datos = new FormData()
    datos.append('archivo', imagen, imagen.type === 'image/webp' ? 'foto.webp' : 'foto.jpg')
    return pedir('POST', `/productos/${id}/imagen`, datos)
  },
  quitarImagenProducto: (id) => pedir('DELETE', `/productos/${id}/imagen`),
  ventas: (filtros = {}) => pedir('GET', `/ventas${qs(filtros)}`),
  registrarVenta: (v) => pedir('POST', '/ventas', v),
  proveedores: (filtros = {}) => pedir('GET', `/proveedores${qs(filtros)}`),
  crearProveedor: (p) => pedir('POST', '/proveedores', p),
  actualizarProveedor: (id, p) => pedir('PUT', `/proveedores/${id}`, p),
  cambiarEstadoProveedor: (id, activo) => pedir('PUT', `/proveedores/${id}/activo?valor=${activo}`),
  compras: (filtros = {}) => pedir('GET', `/compras${qs(filtros)}`),
  registrarCompra: (c) => pedir('POST', '/compras', c),
  costoIncluyeIva: () => pedir('GET', '/compras/costo-incluye-iva'),
  facturarCompra: (id, f) => pedir('POST', `/compras/${id}/factura`, f),
  gastos: (filtros = {}) => pedir('GET', `/gastos${qs(filtros)}`),
  registrarGasto: (g) => pedir('POST', '/gastos', g),
  actualizarGasto: (id, g) => pedir('PUT', `/gastos/${id}`, g),
  eliminarGasto: (id) => pedir('DELETE', `/gastos/${id}`),
  // Cuenta corriente de proveedores
  conceptosRetencion: (filtros = {}) => pedir('GET', `/conceptos-retencion${qs(filtros)}`),
  saldosProveedores: (filtros = {}) => pedir('GET', `/cuenta-corriente-proveedores/saldos${qs(filtros)}`),
  cuentaCorriente: (proveedorId, filtros = {}) => pedir('GET', `/cuenta-corriente-proveedores/${proveedorId}${qs(filtros)}`),
  comprobantes: (filtros = {}) => pedir('GET', `/comprobantes-proveedor${qs(filtros)}`),
  comprobante: (id) => pedir('GET', `/comprobantes-proveedor/${id}`),
  crearComprobante: (c) => pedir('POST', '/comprobantes-proveedor', c),
  anularComprobante: (id, motivo, rowVersion) => pedir('POST', `/comprobantes-proveedor/${id}/anulacion`, { motivo, rowVersion }),
  aplicarCreditos: (a) => pedir('POST', '/comprobantes-proveedor/aplicaciones', a),
  desaplicarCredito: (imputacionId) => pedir('DELETE', `/comprobantes-proveedor/imputaciones/${imputacionId}`),
  ordenesPago: (filtros = {}) => pedir('GET', `/ordenes-pago${qs(filtros)}`),
  ordenPago: (id) => pedir('GET', `/ordenes-pago/${id}`),
  previsualizarOrdenPago: (o) => pedir('POST', '/ordenes-pago/previsualizacion', o),
  emitirOrdenPago: (o) => pedir('POST', '/ordenes-pago', o),
  anularOrdenPago: (id, motivo, rowVersion) => pedir('POST', `/ordenes-pago/${id}/anulacion`, { motivo, rowVersion }),
  certificadoRetencion: (retencionId) => pedir('GET', `/ordenes-pago/retenciones/${retencionId}/certificado`),

  // utcOffset: el navegador informa su diferencia con UTC para agrupar por día y hora local
  estadisticas: (filtros = {}) => pedir('GET', `/estadisticas${qs({ ...filtros, utcOffset: -new Date().getTimezoneOffset() })}`)
}

// --- Constantes y formatos ---
export const MEDIOS_PAGO = {
  Efectivo: 'Efectivo', TarjetaDebito: 'Tarjeta débito', TarjetaCredito: 'Tarjeta crédito',
  Transferencia: 'Transferencia', MercadoPago: 'Mercado Pago', CuentaCorriente: 'Cuenta corriente'
}
export const CATEGORIAS_GASTO = {
  Alquiler: 'Alquiler', Luz: 'Luz', Gas: 'Gas', Agua: 'Agua', Internet: 'Internet', Telefonia: 'Telefonía',
  Impuestos: 'Impuestos', Sueldos: 'Sueldos', Servicios: 'Servicios', Mantenimiento: 'Mantenimiento', Otros: 'Otros'
}

// Cuenta corriente de proveedores (claves = nombres de los enums de la Api)
export const TIPOS_COMPROBANTE = {
  Factura: 'Factura', NotaDebito: 'Nota de débito', NotaCredito: 'Nota de crédito',
  DebitoInterno: 'Débito interno', CreditoInterno: 'Crédito interno'
}
export const esDebito = (tipo) => tipo === 'Factura' || tipo === 'NotaDebito' || tipo === 'DebitoInterno'
export const esInterno = (tipo) => tipo === 'DebitoInterno' || tipo === 'CreditoInterno'
export const LETRAS = ['A', 'B', 'C', 'M']
export const discriminaIva = (letra) => letra === 'A' || letra === 'M'
export const ALICUOTAS_IVA = { Veintiuno: 21, DiezComaCinco: 10.5, Veintisiete: 27, Cinco: 5, DosComaCinco: 2.5, Cero: 0 }
export const TIPOS_TRIBUTO = {
  PercepcionIva: 'Percepción IVA', PercepcionIngresosBrutos: 'Percepción IIBB', PercepcionGanancias: 'Percepción Ganancias',
  ImpuestoInterno: 'Impuestos internos', ImpuestoMunicipal: 'Impuesto municipal', Otro: 'Otro tributo'
}
export const CONDICIONES_IVA = {
  ResponsableInscripto: 'Responsable inscripto', Monotributo: 'Monotributo', Exento: 'Exento',
  NoAlcanzado: 'No alcanzado', ConsumidorFinal: 'Consumidor final'
}
export const MEDIOS_PAGO_PROVEEDOR = { Transferencia: 'Transferencia', Efectivo: 'Efectivo', Cheque: 'Cheque', ECheq: 'eCheq' }
export const esCheque = (medio) => medio === 'Cheque' || medio === 'ECheq'
export const IMPUESTOS_RETENCION = { Ganancias: 'Ganancias', Iva: 'IVA', IngresosBrutos: 'Ingresos brutos', Suss: 'SUSS' }
export const ESTADOS_COMPROBANTE = {
  Pendiente: { texto: 'Pendiente', tono: 'naranja' }, Parcial: { texto: 'Parcial', tono: 'azul' },
  Cancelado: { texto: 'Cancelado', tono: 'verde' }, Anulado: { texto: 'Anulado', tono: 'gris' }
}
export const numeroOrden = (n) => String(n).padStart(8, '0')
/** Redondeo a centavos (evita arrastrar 0,1 + 0,2 de JavaScript). */
export const centavos = (n) => Math.round((Number(n) || 0) * 100) / 100

export const pesos = (n) => Number(n ?? 0).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
export const numero = (n) => Number(n ?? 0).toLocaleString('es-AR', { maximumFractionDigits: 3 })
export const fecha = (f) => (f ? new Date(f).toLocaleString('es-AR', { dateStyle: 'short', timeStyle: 'short' }) : '—')
export const fechaCorta = (f) => (f ? new Date(f).toLocaleDateString('es-AR') : '—')
export const porcentaje = (n) => `${Number(n ?? 0).toLocaleString('es-AR', { maximumFractionDigits: 2 })} %`
export const fechaISO = (f) => (f ? new Date(f).toLocaleDateString('sv') : '')
export const hoyISO = () => new Date().toLocaleDateString('sv')   // yyyy-mm-dd en hora local
