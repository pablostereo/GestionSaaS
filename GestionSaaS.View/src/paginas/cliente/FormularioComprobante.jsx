import { useEffect, useState } from 'react'
import {
  ALICUOTAS_IVA, api, centavos, discriminaIva, esDebito, esInterno, fechaCorta, hoyISO, LETRAS, pesos, TIPOS_COMPROBANTE
} from '../../api.js'
import { Campo } from '../../componentes/Comunes.jsx'
import { aFacturaDto, aTributoDto, CamposFacturaCompra, facturaVacia, LineasTributos, totalTributos } from '../../componentes/Facturacion.jsx'
import Icono from '../../componentes/Icono.jsx'
import Modal from '../../componentes/Modal.jsx'

const ivaVacio = () => ({ alicuota: 'Veintiuno', base: '' })
const importeIva = (l) => centavos((+l.base || 0) * ALICUOTAS_IVA[l.alicuota] / 100)

/**
 * Alta de factura, nota de débito / crédito o ajuste interno de un proveedor.
 * Si es una factura de mercadería, se puede vincular a una compra sin facturar: los importes salen de la compra.
 */
export default function FormularioComprobante({ proveedorId: proveedorFijo, onCerrar, onGuardado }) {
  const [proveedores, setProveedores] = useState([])
  const [conceptos, setConceptos] = useState([])
  const [compras, setCompras] = useState([])              // compras sin facturar del proveedor elegido
  const [costoIncluyeIva, setCostoIncluyeIva] = useState(false)
  const [form, setForm] = useState({
    proveedorId: proveedorFijo ? String(proveedorFijo) : '', tipo: 'Factura', letra: 'A', puntoVenta: '', numero: '',
    fechaEmision: hoyISO(), fechaVencimiento: '', ivas: [ivaVacio()], noGravado: '', exento: '', tributos: [],
    conceptoGananciasId: '', observaciones: ''
  })
  const [compraId, setCompraId] = useState('')
  const [factura, setFactura] = useState(facturaVacia())
  const [error, setError] = useState('')
  const [enviando, setEnviando] = useState(false)

  useEffect(() => {
    Promise.all([api.proveedores({ soloActivos: true }), api.conceptosRetencion({ soloActivos: true }), api.costoIncluyeIva()])
      .then(([prov, conc, iva]) => {
        setProveedores(prov)
        setConceptos(conc.filter((c) => c.impuesto === 'Ganancias'))
        setCostoIncluyeIva(iva.costoIncluyeIva)
      })
      .catch((e) => setError(e.message))
  }, [])

  useEffect(() => {
    setCompraId('')
    if (!form.proveedorId) { setCompras([]); return }
    api.compras({ proveedorId: form.proveedorId, sinFacturar: true }).then(setCompras).catch(() => setCompras([]))
  }, [form.proveedorId])

  const cambiar = (campo) => (e) => setForm({ ...form, [campo]: e.target.value })
  const interno = esInterno(form.tipo)
  const conIva = !interno && discriminaIva(form.letra)
  const compra = compras.find((c) => c.id === +compraId)

  const neto = conIva ? centavos(form.ivas.reduce((s, l) => s + (+l.base || 0), 0)) : 0
  const iva = conIva ? centavos(form.ivas.reduce((s, l) => s + importeIva(l), 0)) : 0
  const percepciones = interno ? 0 : totalTributos(form.tributos)
  const total = centavos(neto + iva + (+form.noGravado || 0) + (+form.exento || 0) + percepciones)

  const guardar = async (e) => {
    e.preventDefault()
    setError('')
    setEnviando(true)
    try {
      if (compra) {
        const f = await api.facturarCompra(compra.id, aFacturaDto(factura))
        onGuardado(`Factura ${f.numeroCompleto} cargada y vinculada a la compra #${compra.id}`)
        return
      }
      const c = await api.crearComprobante({
        proveedorId: +form.proveedorId,
        tipo: form.tipo,
        letra: interno ? 'X' : form.letra,
        puntoVenta: interno ? 0 : +form.puntoVenta,
        numero: interno ? 0 : +form.numero,
        fechaEmision: form.fechaEmision,
        fechaContable: null,
        fechaVencimiento: form.fechaVencimiento || null,
        noGravado: +form.noGravado || 0,
        exento: interno ? 0 : +form.exento || 0,
        alicuotas: conIva ? form.ivas.filter((l) => +l.base > 0).map((l) => ({ alicuota: l.alicuota, baseImponible: +l.base, importe: null })) : [],
        tributos: interno ? [] : form.tributos.map(aTributoDto),
        conceptoGananciasId: form.conceptoGananciasId ? +form.conceptoGananciasId : null,
        observaciones: form.observaciones.trim() || null
      })
      onGuardado(`${TIPOS_COMPROBANTE[c.tipo]} ${c.numeroCompleto} cargada por ${pesos(c.total)}`)
    } catch (err) {
      setError(err.message)
      setEnviando(false)
    }
  }

  return (
    <Modal titulo="Cargar comprobante de proveedor" onCerrar={onCerrar} ancho={760}>
      <form onSubmit={guardar} className="formulario">
        {error && <div className="alerta alerta-error">{error}</div>}

        <div className="grilla-2">
          <Campo etiqueta="Proveedor">
            <select value={form.proveedorId} onChange={cambiar('proveedorId')} required disabled={!!proveedorFijo} autoFocus={!proveedorFijo}>
              <option value="">Elegir proveedor…</option>
              {proveedores.map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
            </select>
          </Campo>
          <Campo etiqueta="Tipo">
            <select value={form.tipo} onChange={(e) => { setForm({ ...form, tipo: e.target.value }); setCompraId('') }}>
              {Object.entries(TIPOS_COMPROBANTE).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </Campo>
        </div>

        {form.tipo === 'Factura' && compras.length > 0 && (
          <Campo etiqueta="Compra de mercadería" ayuda="Si la factura es de una compra ya registrada, elegila: los importes salen de la compra.">
            <select value={compraId} onChange={(e) => setCompraId(e.target.value)}>
              <option value="">No: es una factura sin compra (servicios, fletes…)</option>
              {compras.map((c) => (
                <option key={c.id} value={c.id}>
                  Compra #{c.id} del {fechaCorta(c.fecha)} · {pesos(c.montoTotal)}{c.numeroComprobante ? ` · remito ${c.numeroComprobante}` : ''}
                </option>
              ))}
            </select>
          </Campo>
        )}

        {compra ? (
          <CamposFacturaCompra factura={factura} onChange={setFactura} montoCompra={compra.montoTotal} costoIncluyeIva={costoIncluyeIva} />
        ) : (
          <>
            <div className="grilla-2">
              {!interno && (
                <>
                  <Campo etiqueta="Letra">
                    <select value={form.letra} onChange={cambiar('letra')}>
                      {LETRAS.map((l) => <option key={l} value={l}>{l}</option>)}
                    </select>
                  </Campo>
                  <Campo etiqueta="Punto de venta">
                    <input type="number" min="1" max="99999" value={form.puntoVenta} onChange={cambiar('puntoVenta')} required />
                  </Campo>
                  <Campo etiqueta="Número">
                    <input type="number" min="1" max="99999999" value={form.numero} onChange={cambiar('numero')} required />
                  </Campo>
                </>
              )}
              <Campo etiqueta="Fecha de emisión">
                <input type="date" value={form.fechaEmision} max={hoyISO()} onChange={cambiar('fechaEmision')} required />
              </Campo>
              {esDebito(form.tipo) && (
                <Campo etiqueta="Vencimiento">
                  <input type="date" value={form.fechaVencimiento} min={form.fechaEmision} onChange={cambiar('fechaVencimiento')} />
                </Campo>
              )}
            </div>
            {interno && <p className="texto-suave">Los ajustes internos se numeran solos (X-0000-…) y no llevan IVA ni percepciones.</p>}

            {conIva && (
              <div className="formulario">
                <table className="tabla-editable tabla-compacta">
                  <thead><tr><th>Alícuota IVA</th><th className="num">Neto gravado</th><th className="num">IVA</th><th></th></tr></thead>
                  <tbody>
                    {form.ivas.map((l, i) => (
                      <tr key={i}>
                        <td>
                          <select value={l.alicuota} onChange={(e) => setForm({ ...form, ivas: form.ivas.map((x, j) => (j === i ? { ...x, alicuota: e.target.value } : x)) })}>
                            {Object.entries(ALICUOTAS_IVA).map(([k, v]) => <option key={k} value={k}>{v} %</option>)}
                          </select>
                        </td>
                        <td><input type="number" step="0.01" min="0" value={l.base}
                                   onChange={(e) => setForm({ ...form, ivas: form.ivas.map((x, j) => (j === i ? { ...x, base: e.target.value } : x)) })} /></td>
                        <td className="num">{pesos(importeIva(l))}</td>
                        <td>
                          {form.ivas.length > 1 && (
                            <button type="button" className="btn-icono peligro" title="Quitar" onClick={() => setForm({ ...form, ivas: form.ivas.filter((_, j) => j !== i) })}>
                              <Icono nombre="cerrar" tamano={16} />
                            </button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                <div>
                  <button type="button" className="btn btn-enlace" onClick={() => setForm({ ...form, ivas: [...form.ivas, ivaVacio()] })}>
                    <Icono nombre="mas" tamano={14} /> Otra alícuota
                  </button>
                </div>
              </div>
            )}

            <div className="grilla-2">
              <Campo etiqueta={interno ? 'Importe' : conIva ? 'No gravado' : `Importe (la ${form.letra} no discrimina IVA)`}>
                <input type="number" step="0.01" min="0" value={form.noGravado} onChange={cambiar('noGravado')} required={interno} />
              </Campo>
              {!interno && (
                <Campo etiqueta="Exento">
                  <input type="number" step="0.01" min="0" value={form.exento} onChange={cambiar('exento')} />
                </Campo>
              )}
            </div>

            {!interno && <LineasTributos tributos={form.tributos} onChange={(tributos) => setForm({ ...form, tributos })} />}

            {esDebito(form.tipo) && !interno && conceptos.length > 0 && (
              <Campo etiqueta="Concepto de Ganancias" ayuda="Para la retención al pagarlo. Si no se elige, se usa el del proveedor.">
                <select value={form.conceptoGananciasId} onChange={cambiar('conceptoGananciasId')}>
                  <option value="">El del proveedor</option>
                  {conceptos.map((c) => <option key={c.id} value={c.id}>{c.codigo} · {c.descripcion}</option>)}
                </select>
              </Campo>
            )}

            <Campo etiqueta="Observaciones">
              <input value={form.observaciones} onChange={cambiar('observaciones')} maxLength={500} placeholder="Opcional" />
            </Campo>

            <div className="resumen-importes">
              {conIva && <><span>Neto gravado</span><strong>{pesos(neto)}</strong><span>IVA</span><strong>{pesos(iva)}</strong></>}
              {percepciones > 0 && <><span>Percepciones</span><strong>{pesos(percepciones)}</strong></>}
              <div className="separador" />
              <span>Total</span><strong className="resumen-total">{pesos(total)}</strong>
            </div>
          </>
        )}

        <div className="modal-pie">
          <button type="button" className="btn btn-secundario" onClick={onCerrar}>Cancelar</button>
          <button className="btn btn-primario" disabled={enviando || !form.proveedorId || (!compra && total <= 0)}>
            {compra ? 'Cargar factura de la compra' : 'Guardar comprobante'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
