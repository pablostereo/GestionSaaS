import { ALICUOTAS_IVA, centavos, discriminaIva, hoyISO, LETRAS, pesos, TIPOS_TRIBUTO } from '../api.js'
import { Campo } from './Comunes.jsx'
import Icono from './Icono.jsx'

// Campos compartidos para cargar facturas de proveedor: percepciones y factura de una compra.

export const tributoVacio = () => ({ tipo: 'PercepcionIngresosBrutos', jurisdiccion: '', base: '', alicuota: '', importe: '' })
export const totalTributos = (tributos) => centavos(tributos.reduce((s, t) => s + (+t.importe || 0), 0))
export const aTributoDto = (t) => ({
  tipo: t.tipo, jurisdiccion: t.jurisdiccion.trim() || null,
  baseImponible: +t.base || 0, alicuota: +t.alicuota || 0, importe: +t.importe || 0
})

/** Percepciones y otros tributos del comprobante. El importe se propone como base × alícuota y se puede corregir. */
export function LineasTributos({ tributos, onChange }) {
  const cambiar = (i, campo, valor) => {
    const t = { ...tributos[i], [campo]: valor }
    if ((campo === 'base' || campo === 'alicuota') && t.base !== '' && t.alicuota !== '')
      t.importe = String(centavos(+t.base * +t.alicuota / 100))
    onChange(tributos.map((x, j) => (j === i ? t : x)))
  }

  return (
    <div className="formulario">
      {tributos.length > 0 && (
        <div className="tabla-scroll"><table className="tabla-editable tabla-compacta">
          <thead><tr><th>Percepción / tributo</th><th>Jurisdicción</th><th className="num">Base</th><th className="num">Alíc. %</th><th className="num">Importe</th><th></th></tr></thead>
          <tbody>
            {tributos.map((t, i) => (
              <tr key={i}>
                <td>
                  <select value={t.tipo} onChange={(e) => cambiar(i, 'tipo', e.target.value)}>
                    {Object.entries(TIPOS_TRIBUTO).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
                  </select>
                </td>
                <td><input value={t.jurisdiccion} onChange={(e) => cambiar(i, 'jurisdiccion', e.target.value)} maxLength={50} placeholder="Ej.: Buenos Aires" /></td>
                <td><input type="number" step="0.01" min="0" value={t.base} onChange={(e) => cambiar(i, 'base', e.target.value)} /></td>
                <td><input type="number" step="0.01" min="0" max="100" value={t.alicuota} onChange={(e) => cambiar(i, 'alicuota', e.target.value)} /></td>
                <td><input type="number" step="0.01" min="0" value={t.importe} onChange={(e) => cambiar(i, 'importe', e.target.value)} required /></td>
                <td>
                  <button type="button" className="btn-icono peligro" title="Quitar" onClick={() => onChange(tributos.filter((_, j) => j !== i))}>
                    <Icono nombre="cerrar" tamano={16} />
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table></div>
      )}
      <div>
        <button type="button" className="btn btn-enlace" onClick={() => onChange([...tributos, tributoVacio()])}>
          <Icono nombre="mas" tamano={14} /> Agregar percepción
        </button>
      </div>
    </div>
  )
}

// ----- Factura de una compra de mercadería -----

export const facturaVacia = () => ({
  letra: 'A', puntoVenta: '', numero: '', fechaEmision: hoyISO(), fechaVencimiento: '', alicuota: 'Veintiuno', tributos: []
})

export const aFacturaDto = (f) => ({
  letra: f.letra,
  puntoVenta: +f.puntoVenta,
  numero: +f.numero,
  fechaEmision: f.fechaEmision || null,
  fechaVencimiento: f.fechaVencimiento || null,
  alicuota: discriminaIva(f.letra) ? f.alicuota : null,
  tributos: f.tributos.map(aTributoDto),
  observaciones: null
})

/**
 * Cómo queda la factura a partir del total de la compra. Es la misma regla que aplica la Api (ReglaIvaCompra):
 * - Comercio Responsable Inscripto y letra A/M: el costo es neto y el IVA se suma.
 * - Otro comercio y letra A/M: el costo ya incluye IVA y se desglosa.
 * - Letra B/C: todo va como no gravado.
 */
export function desgloseFactura(montoCompra, factura, costoIncluyeIva) {
  const percepciones = totalTributos(factura.tributos)
  if (!discriminaIva(factura.letra)) return { neto: 0, iva: 0, noGravado: centavos(montoCompra), percepciones, total: centavos(montoCompra + percepciones) }
  const pct = ALICUOTAS_IVA[factura.alicuota] / 100
  const neto = centavos(costoIncluyeIva ? montoCompra / (1 + pct) : montoCompra)
  const iva = centavos(costoIncluyeIva ? montoCompra - neto : montoCompra * pct)
  return { neto, iva, noGravado: 0, percepciones, total: centavos(neto + iva + percepciones) }
}

/** Datos de la factura de una compra: los importes salen del total de la compra. */
export function CamposFacturaCompra({ factura, onChange, montoCompra, costoIncluyeIva }) {
  const cambiar = (campo) => (e) => onChange({ ...factura, [campo]: e.target.value })
  const d = desgloseFactura(montoCompra, factura, costoIncluyeIva)

  return (
    <div className="formulario">
      <div className="grilla-2">
        <Campo etiqueta="Letra">
          <select value={factura.letra} onChange={cambiar('letra')}>
            {LETRAS.map((l) => <option key={l} value={l}>{l}</option>)}
          </select>
        </Campo>
        <Campo etiqueta="Punto de venta">
          <input type="number" min="1" max="99999" value={factura.puntoVenta} onChange={cambiar('puntoVenta')} required />
        </Campo>
        <Campo etiqueta="Número">
          <input type="number" min="1" max="99999999" value={factura.numero} onChange={cambiar('numero')} required />
        </Campo>
        {discriminaIva(factura.letra) && (
          <Campo etiqueta="Alícuota IVA">
            <select value={factura.alicuota} onChange={cambiar('alicuota')}>
              {Object.entries(ALICUOTAS_IVA).map(([k, v]) => <option key={k} value={k}>{v} %</option>)}
            </select>
          </Campo>
        )}
        <Campo etiqueta="Fecha de emisión">
          <input type="date" value={factura.fechaEmision} max={hoyISO()} onChange={cambiar('fechaEmision')} />
        </Campo>
        <Campo etiqueta="Vencimiento">
          <input type="date" value={factura.fechaVencimiento} min={factura.fechaEmision} onChange={cambiar('fechaVencimiento')} />
        </Campo>
      </div>

      <LineasTributos tributos={factura.tributos} onChange={(tributos) => onChange({ ...factura, tributos })} />

      <div className="resumen-importes">
        {discriminaIva(factura.letra) ? (
          <>
            <span>Neto gravado</span><strong>{pesos(d.neto)}</strong>
            <span>IVA {ALICUOTAS_IVA[factura.alicuota]} %</span><strong>{pesos(d.iva)}</strong>
          </>
        ) : (
          <><span>No gravado (la factura {factura.letra} no discrimina IVA)</span><strong>{pesos(d.noGravado)}</strong></>
        )}
        {d.percepciones > 0 && <><span>Percepciones</span><strong>{pesos(d.percepciones)}</strong></>}
        <div className="separador" />
        <span>Total de la factura</span><strong className="resumen-total">{pesos(d.total)}</strong>
      </div>
    </div>
  )
}
