import { useEffect, useRef, useState } from 'react'
import {
  api, centavos, esCheque, esDebito, fechaCorta, hoyISO, IMPUESTOS_RETENCION, MEDIOS_PAGO_PROVEEDOR, numeroOrden, pesos, porcentaje,
  TIPOS_COMPROBANTE
} from '../../api.js'
import { Campo, Cargando } from '../../componentes/Comunes.jsx'
import Icono from '../../componentes/Icono.jsx'
import Modal from '../../componentes/Modal.jsx'
import CertificadoRetencion from './CertificadoRetencion.jsx'

const medioVacio = (importe = '') => ({
  medio: 'Transferencia', importe, referencia: '', banco: '', numeroCheque: '', fechaEmisionCheque: hoyISO(), fechaPagoCheque: ''
})
const retencionVacia = () => ({ conceptoRetencionId: '', base: '', alicuota: '', importe: '' })
const suma = (valores) => centavos(valores.reduce((s, v) => s + (+v || 0), 0))

/**
 * Orden de pago en pasos: 1) proveedor, 2) qué se cancela (comprobantes, créditos, anticipo),
 * 3) retenciones (Ganancias la calcula la Api con Previsualizar; IVA/IIBB/SUSS a mano), 4) medios de pago por el neto.
 */
export default function NuevaOrdenPago({ proveedorId: proveedorInicial, onCerrar, onEmitida }) {
  const [proveedores, setProveedores] = useState([])
  const [conceptosManuales, setConceptosManuales] = useState([])
  const [proveedorId, setProveedorId] = useState(proveedorInicial ? String(proveedorInicial) : '')
  const [cuenta, setCuenta] = useState(null)
  const [debitos, setDebitos] = useState({})        // id comprobante → importe a cancelar (texto)
  const [creditos, setCreditos] = useState({})      // "c{id}" / "o{id}" → importe a aplicar (texto)
  const [anticipo, setAnticipo] = useState('')
  const [manuales, setManuales] = useState([])
  const [medios, setMedios] = useState([medioVacio()])
  const [observaciones, setObservaciones] = useState('')
  const [previa, setPrevia] = useState(null)
  const [calculando, setCalculando] = useState(false)
  const [errorPrevia, setErrorPrevia] = useState('')
  const [error, setError] = useState('')
  const [enviando, setEnviando] = useState(false)
  const [emitida, setEmitida] = useState(null)
  const [certificado, setCertificado] = useState(null)
  const consulta = useRef(0)                          // descarta respuestas de previsualizaciones viejas

  useEffect(() => {
    Promise.all([api.proveedores({ soloActivos: true }), api.conceptosRetencion({ soloActivos: true })])
      .then(([prov, conc]) => { setProveedores(prov); setConceptosManuales(conc.filter((c) => !c.calculoAutomatico)) })
      .catch((e) => setError(e.message))
  }, [])

  // Al elegir proveedor: sus pendientes. Se proponen todas las facturas por su saldo; los créditos quedan sin aplicar.
  useEffect(() => {
    setCuenta(null); setDebitos({}); setCreditos({}); setAnticipo(''); setPrevia(null); setErrorPrevia('')
    if (!proveedorId) return
    api.cuentaCorriente(proveedorId)
      .then((c) => {
        setCuenta(c)
        setDebitos(Object.fromEntries(c.pendientes.filter((p) => esDebito(p.tipo)).map((p) => [p.id, String(p.saldo)])))
      })
      .catch((e) => setError(e.message))
  }, [proveedorId])

  const listaDebitos = cuenta?.pendientes.filter((p) => esDebito(p.tipo)) ?? []
  const listaCreditos = cuenta ? [
    ...cuenta.pendientes.filter((p) => !esDebito(p.tipo)).map((p) => ({ clave: `c${p.id}`, comprobanteId: p.id, texto: `${TIPOS_COMPROBANTE[p.tipo]} ${p.numeroCompleto}`, saldo: p.saldo })),
    ...cuenta.anticipos.map((a) => ({ clave: `o${a.ordenPagoId}`, ordenPagoId: a.ordenPagoId, texto: `Anticipo OP ${numeroOrden(a.numero)} (${fechaCorta(a.fecha)})`, saldo: a.saldo }))
  ] : []

  const armarDto = (conMedios) => ({
    proveedorId: +proveedorId,
    fecha: null,
    comprobantes: Object.entries(debitos).filter(([, v]) => +v > 0).map(([id, v]) => ({ comprobanteId: +id, importe: +v })),
    creditos: listaCreditos.filter((c) => +creditos[c.clave] > 0)
      .map((c) => ({ comprobanteId: c.comprobanteId ?? null, ordenPagoId: c.ordenPagoId ?? null, importe: +creditos[c.clave] })),
    anticipo: +anticipo || 0,
    medios: conMedios ? medios.filter((m) => +m.importe > 0).map((m) => ({
      medio: m.medio, importe: +m.importe || 0, referencia: m.referencia.trim() || null,
      banco: esCheque(m.medio) ? m.banco.trim() || null : null,
      numeroCheque: esCheque(m.medio) ? m.numeroCheque.trim() || null : null,
      fechaEmisionCheque: esCheque(m.medio) ? m.fechaEmisionCheque || null : null,
      fechaPagoCheque: esCheque(m.medio) ? m.fechaPagoCheque || null : null
    })) : [],
    retencionesManuales: manuales.filter((r) => r.conceptoRetencionId)
      .map((r) => ({ conceptoRetencionId: +r.conceptoRetencionId, baseImponible: +r.base || 0, alicuota: +r.alicuota || 0, importe: +r.importe || 0 })),
    observaciones: observaciones.trim() || null
  })

  // Previsualizar cada vez que cambia lo que se cancela o las retenciones manuales (no depende de los medios)
  const claveCalculo = JSON.stringify([proveedorId, debitos, creditos, anticipo, manuales])
  useEffect(() => {
    if (!cuenta) return
    const dto = armarDto(false)
    if (!dto.comprobantes.length && !dto.anticipo) { setPrevia(null); setErrorPrevia(''); return }
    const nro = ++consulta.current
    setCalculando(true)
    const t = setTimeout(() => {
      api.previsualizarOrdenPago(dto)
        .then((p) => { if (nro === consulta.current) { setPrevia(p); setErrorPrevia('') } })
        .catch((e) => { if (nro === consulta.current) { setPrevia(null); setErrorPrevia(e.message) } })
        .finally(() => { if (nro === consulta.current) setCalculando(false) })
    }, 350)
    return () => clearTimeout(t)
  }, [claveCalculo, cuenta])

  const totalMedios = suma(medios.map((m) => m.importe))
  const neto = previa?.netoAPagar ?? 0
  const diferencia = centavos(neto - totalMedios)
  // Neto 0 es válido: todo se cancela con créditos y retenciones, sin medios de pago
  const listo = previa && !calculando && previa.totalACancelar > 0 && diferencia === 0

  const completarConNeto = () => {
    const otros = suma(medios.slice(0, -1).map((m) => m.importe))
    const resto = centavos(neto - otros)
    if (resto > 0) setMedios(medios.map((m, i) => (i === medios.length - 1 ? { ...m, importe: String(resto) } : m)))
  }

  const cambiarMedio = (i, campo) => (e) => setMedios(medios.map((m, j) => (j === i ? { ...m, [campo]: e.target.value } : m)))
  const cambiarManual = (i, campo) => (e) => setManuales(manuales.map((r, j) => {
    if (j !== i) return r
    const nueva = { ...r, [campo]: e.target.value }
    if ((campo === 'base' || campo === 'alicuota') && nueva.base !== '' && nueva.alicuota !== '')
      nueva.importe = String(centavos(+nueva.base * +nueva.alicuota / 100))
    return nueva
  }))

  const emitir = async () => {
    setError('')
    setEnviando(true)
    try {
      setEmitida(await api.emitirOrdenPago(armarDto(true)))
      onEmitida()
    } catch (e) {
      setError(e.message)
      setEnviando(false)
      // 409: otro usuario pagó o modificó estos comprobantes; se recargan los saldos
      if (e.status === 409) {
        const id = proveedorId
        setProveedorId('')
        setTimeout(() => setProveedorId(id))
      }
    }
  }

  // ----- Resultado -----
  if (emitida) {
    const conCertificado = emitida.retenciones.filter((r) => r.numeroCertificado)
    return (
      <Modal titulo={`Orden de pago ${numeroOrden(emitida.numero)} emitida`} onCerrar={onCerrar} ancho={560}>
        <div className="formulario">
          <div className="resumen-importes">
            <span>Proveedor</span><strong>{emitida.proveedor}</strong>
            <span>Pagado con medios</span><strong>{pesos(emitida.totalMedios)}</strong>
            <span>Retenciones</span><strong>{pesos(emitida.totalRetenciones)}</strong>
            {emitida.saldo > 0 && <><span>Queda como anticipo</span><strong>{pesos(emitida.saldo)}</strong></>}
            <div className="separador" />
            <span>Total de la orden</span><strong className="resumen-total">{pesos(emitida.total)}</strong>
          </div>
          {conCertificado.length > 0 && (
            <div className="acciones acciones-envolver">
              {conCertificado.map((r) => (
                <button key={r.id} className="btn btn-secundario" onClick={() => setCertificado(r.id)}>
                  <Icono nombre="imprimir" /> Certificado {numeroOrden(r.numeroCertificado)} · {IMPUESTOS_RETENCION[r.impuesto]}
                </button>
              ))}
            </div>
          )}
          <div className="modal-pie"><button className="btn btn-primario" onClick={onCerrar}>Listo</button></div>
        </div>
        {certificado && <CertificadoRetencion retencionId={certificado} onCerrar={() => setCertificado(null)} />}
      </Modal>
    )
  }

  // ----- Armado -----
  return (
    <Modal titulo="Nueva orden de pago" onCerrar={onCerrar} ancho={980}>
      <div className="formulario">

        <section className="paso">
          <div className="paso-titulo"><h4>1. Proveedor</h4></div>
          <select value={proveedorId} onChange={(e) => setProveedorId(e.target.value)} autoFocus={!proveedorInicial}>
            <option value="">Elegir proveedor…</option>
            {proveedores.map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
          </select>
        </section>

        {proveedorId && !cuenta && <Cargando />}
        {cuenta && (
          <>
            <section className="paso">
              <div className="paso-titulo">
                <h4>2. Qué se paga</h4>
                {listaDebitos.length > 0 && (
                  <div className="acciones">
                    <button type="button" className="btn btn-enlace" onClick={() => setDebitos(Object.fromEntries(listaDebitos.map((d) => [d.id, String(d.saldo)])))}>Todo</button>
                    <button type="button" className="btn btn-enlace" onClick={() => setDebitos({})}>Nada</button>
                  </div>
                )}
              </div>
              <table className="tabla-editable tabla-compacta">
                <thead><tr><th></th><th>Comprobante</th><th>Vence</th><th className="num">Saldo</th><th className="num" style={{ width: 150 }}>A cancelar</th></tr></thead>
                <tbody>
                  {listaDebitos.map((d) => {
                    const marcado = debitos[d.id] !== undefined
                    return (
                      <tr key={d.id}>
                        <td><input type="checkbox" checked={marcado} onChange={(e) => {
                          const n = { ...debitos }
                          if (e.target.checked) n[d.id] = String(d.saldo); else delete n[d.id]
                          setDebitos(n)
                        }} /></td>
                        <td>{TIPOS_COMPROBANTE[d.tipo]} {d.numeroCompleto}</td>
                        <td>{fechaCorta(d.fechaVencimiento ?? d.fechaEmision)}</td>
                        <td className="num">{pesos(d.saldo)}</td>
                        <td>{marcado && <input type="number" step="0.01" min="0.01" max={d.saldo} value={debitos[d.id]}
                                                onChange={(e) => setDebitos({ ...debitos, [d.id]: e.target.value })} />}</td>
                      </tr>
                    )
                  })}
                  {listaDebitos.length === 0 && <tr><td colSpan={5} className="vacio">No tiene comprobantes pendientes: podés hacer un anticipo.</td></tr>}
                </tbody>
              </table>

              {listaCreditos.length > 0 && listaDebitos.length > 0 && (
                <>
                  <p className="texto-suave">Créditos a descontar (se aplican primero a las facturas elegidas; no llevan retención):</p>
                  <table className="tabla-editable tabla-compacta">
                    <tbody>
                      {listaCreditos.map((c) => {
                        const marcado = creditos[c.clave] !== undefined
                        return (
                          <tr key={c.clave}>
                            <td style={{ width: 30 }}><input type="checkbox" checked={marcado} onChange={(e) => {
                              const n = { ...creditos }
                              if (e.target.checked) n[c.clave] = String(c.saldo); else delete n[c.clave]
                              setCreditos(n)
                            }} /></td>
                            <td>{c.texto}</td>
                            <td className="num">{pesos(c.saldo)} disponible</td>
                            <td style={{ width: 150 }}>{marcado && <input type="number" step="0.01" min="0.01" max={c.saldo} value={creditos[c.clave]}
                                                                          onChange={(e) => setCreditos({ ...creditos, [c.clave]: e.target.value })} />}</td>
                          </tr>
                        )
                      })}
                    </tbody>
                  </table>
                </>
              )}

              <div className="grilla-2">
                <Campo etiqueta="Anticipo (pago a cuenta)" ayuda="Lo que se paga de más queda a favor para aplicar a facturas futuras. Se retiene sobre el total.">
                  <input type="number" step="0.01" min="0" value={anticipo} onChange={(e) => setAnticipo(e.target.value)} placeholder="0,00" />
                </Campo>
              </div>
            </section>

            <section className="paso">
              <div className="paso-titulo">
                <h4>3. Retenciones</h4>
                {calculando && <span className="texto-suave">Calculando…</span>}
              </div>
              {errorPrevia && <div className="alerta alerta-error">{errorPrevia}</div>}
              {previa && (
                <table className="tabla-compacta">
                  <thead><tr><th>Concepto</th><th className="num">Base del pago</th><th>Detalle</th><th className="num">Retención</th></tr></thead>
                  <tbody>
                    {previa.retenciones.filter((r) => r.impuesto === 'Ganancias').map((r) => (
                      <tr key={r.conceptoRetencionId}>
                        <td>Ganancias · {r.codigo} {r.concepto}</td>
                        <td className="num">{pesos(r.basePago)}</td>
                        <td className="texto-suave">
                          {r.baseAcumuladaAnterior > 0 && <>Pagos del mes {pesos(r.baseAcumuladaAnterior)} · </>}
                          MNS {pesos(r.minimoNoSujeto)} · {r.alicuota ? porcentaje(r.alicuota) : 'escala'}
                          {r.porcentajeExclusion > 0 && <> · exclusión {porcentaje(r.porcentajeExclusion)}</>}
                          {r.retenidoAnterior > 0 && <> · ya retenido {pesos(r.retenidoAnterior)}</>}
                        </td>
                        <td className="num celda-principal">{r.importe > 0 ? pesos(r.importe) : <span className="texto-suave">No corresponde</span>}</td>
                      </tr>
                    ))}
                    {!previa.retenciones.some((r) => r.impuesto === 'Ganancias') && (
                      <tr><td colSpan={4} className="texto-suave">Sin retención de Ganancias (proveedor no sujeto o sin concepto asignado).</td></tr>
                    )}
                  </tbody>
                </table>
              )}

              {manuales.length > 0 && (
                <table className="tabla-editable tabla-compacta">
                  <thead><tr><th>Retención manual</th><th className="num">Base</th><th className="num">Alíc. %</th><th className="num">Importe</th><th></th></tr></thead>
                  <tbody>
                    {manuales.map((r, i) => (
                      <tr key={i}>
                        <td>
                          <select value={r.conceptoRetencionId} onChange={cambiarManual(i, 'conceptoRetencionId')} required>
                            <option value="">Elegir…</option>
                            {conceptosManuales.map((c) => (
                              <option key={c.id} value={c.id}>{IMPUESTOS_RETENCION[c.impuesto]} · {c.descripcion}{c.jurisdiccion ? ` (${c.jurisdiccion})` : ''}</option>
                            ))}
                          </select>
                        </td>
                        <td><input type="number" step="0.01" min="0" value={r.base} onChange={cambiarManual(i, 'base')} /></td>
                        <td><input type="number" step="0.01" min="0" max="100" value={r.alicuota} onChange={cambiarManual(i, 'alicuota')} /></td>
                        <td><input type="number" step="0.01" min="0" value={r.importe} onChange={cambiarManual(i, 'importe')} /></td>
                        <td><button type="button" className="btn-icono peligro" title="Quitar" onClick={() => setManuales(manuales.filter((_, j) => j !== i))}><Icono nombre="cerrar" tamano={16} /></button></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
              {conceptosManuales.length > 0 && (
                <div><button type="button" className="btn btn-enlace" onClick={() => setManuales([...manuales, retencionVacia()])}>
                  <Icono nombre="mas" tamano={14} /> Retención de IVA, IIBB o SUSS
                </button></div>
              )}

              {previa && (
                <div className="resumen-importes">
                  <span>Comprobantes a cancelar</span><strong>{pesos(previa.totalComprobantes)}</strong>
                  {previa.totalCreditosAplicados > 0 && <><span>Créditos aplicados</span><strong>− {pesos(previa.totalCreditosAplicados)}</strong></>}
                  {previa.anticipo > 0 && <><span>Anticipo</span><strong>{pesos(previa.anticipo)}</strong></>}
                  <span>Total de la orden</span><strong>{pesos(previa.totalACancelar)}</strong>
                  <span>Retenciones</span><strong>− {pesos(previa.totalRetenciones)}</strong>
                  <div className="separador" />
                  <span>Neto a pagar</span><strong className="resumen-total">{pesos(previa.netoAPagar)}</strong>
                </div>
              )}
            </section>

            <section className="paso">
              <div className="paso-titulo">
                <h4>4. Medios de pago</h4>
                <div className="acciones">
                  <button type="button" className="btn btn-enlace" onClick={completarConNeto} disabled={!previa}>Completar con el neto</button>
                  <button type="button" className="btn btn-enlace" onClick={() => setMedios([...medios, medioVacio()])}><Icono nombre="mas" tamano={14} /> Otro medio</button>
                </div>
              </div>
              <div className="tabla-scroll"><table className="tabla-editable tabla-compacta">
                <thead><tr><th>Medio</th><th className="num">Importe</th><th>Referencia</th><th>Banco</th><th>Nº cheque</th><th>Emisión</th><th>Pago</th><th></th></tr></thead>
                <tbody>
                  {medios.map((m, i) => (
                    <tr key={i}>
                      <td>
                        <select value={m.medio} onChange={cambiarMedio(i, 'medio')}>
                          {Object.entries(MEDIOS_PAGO_PROVEEDOR).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
                        </select>
                      </td>
                      <td><input type="number" step="0.01" min="0" value={m.importe} onChange={cambiarMedio(i, 'importe')} /></td>
                      <td><input value={m.referencia} onChange={cambiarMedio(i, 'referencia')} maxLength={100} placeholder={m.medio === 'Transferencia' ? 'Nº de operación' : 'Opcional'} /></td>
                      {esCheque(m.medio) ? (
                        <>
                          <td><input value={m.banco} onChange={cambiarMedio(i, 'banco')} maxLength={100} required /></td>
                          <td><input value={m.numeroCheque} onChange={cambiarMedio(i, 'numeroCheque')} maxLength={30} required /></td>
                          <td><input type="date" value={m.fechaEmisionCheque} onChange={cambiarMedio(i, 'fechaEmisionCheque')} /></td>
                          <td><input type="date" value={m.fechaPagoCheque} min={m.fechaEmisionCheque} onChange={cambiarMedio(i, 'fechaPagoCheque')} /></td>
                        </>
                      ) : <td colSpan={4} className="texto-suave">—</td>}
                      <td>{medios.length > 1 && <button type="button" className="btn-icono peligro" title="Quitar" onClick={() => setMedios(medios.filter((_, j) => j !== i))}><Icono nombre="cerrar" tamano={16} /></button>}</td>
                    </tr>
                  ))}
                </tbody>
              </table></div>
              {previa && diferencia !== 0 && (
                <div className="alerta alerta-aviso">
                  Los medios suman {pesos(totalMedios)}: {diferencia > 0 ? `faltan ${pesos(diferencia)}` : `sobran ${pesos(-diferencia)}`} para el neto de {pesos(neto)}.
                </div>
              )}
              <Campo etiqueta="Observaciones">
                <input value={observaciones} onChange={(e) => setObservaciones(e.target.value)} maxLength={500} placeholder="Opcional" />
              </Campo>
            </section>
          </>
        )}

        {/* El error va junto al botón Emitir: arriba quedaba fuera de la vista en órdenes largas */}
        {error && <div className="alerta alerta-error">{error}</div>}
        <div className="modal-pie">
          {previa && <strong className="total-modal">Neto a pagar {pesos(neto)}</strong>}
          <button type="button" className="btn btn-secundario" onClick={onCerrar}>Cancelar</button>
          <button type="button" className="btn btn-primario" onClick={emitir} disabled={!listo || enviando}>Emitir orden de pago</button>
        </div>
      </div>
    </Modal>
  )
}
