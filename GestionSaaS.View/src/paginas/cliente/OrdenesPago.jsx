import { Fragment, useEffect, useState } from 'react'
import {
  api, esCheque, fecha, fechaCorta, IMPUESTOS_RETENCION, MEDIOS_PAGO_PROVEEDOR, numeroOrden, pesos, porcentaje
} from '../../api.js'
import { useAvisos } from '../../componentes/Avisos.jsx'
import { Cargando, Encabezado, Etiqueta, Indicador, Vacio } from '../../componentes/Comunes.jsx'
import { avisarError, ModalAnulacion } from '../../componentes/CuentaCorriente.jsx'
import Icono from '../../componentes/Icono.jsx'
import CertificadoRetencion from './CertificadoRetencion.jsx'
import NuevaOrdenPago from './NuevaOrdenPago.jsx'

const FILTROS_VACIOS = { proveedorId: '', desde: '', hasta: '' }

// Órdenes de pago a proveedores. parametros: { nueva, proveedorId } abre el alta; { ordenId } abre el detalle.
export default function OrdenesPago({ parametros }) {
  const avisar = useAvisos()
  const [ordenes, setOrdenes] = useState(null)
  const [proveedores, setProveedores] = useState([])
  const [filtros, setFiltros] = useState(FILTROS_VACIOS)
  const [abierta, setAbierta] = useState(parametros.ordenId ?? null)
  const [nueva, setNueva] = useState(parametros.nueva ? { proveedorId: parametros.proveedorId } : null)

  const cargar = () => api.ordenesPago(filtros).then(setOrdenes).catch((e) => avisar(e.message, 'error'))
  useEffect(() => { cargar() }, [filtros])
  useEffect(() => { api.proveedores().then(setProveedores).catch(() => {}) }, [])

  const filtrar = (campo) => (e) => setFiltros({ ...filtros, [campo]: e.target.value })
  const hayFiltros = filtros.proveedorId || filtros.desde || filtros.hasta
  const vigentes = ordenes?.filter((o) => !o.anulada) ?? []
  const suma = (campo) => vigentes.reduce((s, o) => s + o[campo], 0)

  return (
    <>
      <Encabezado titulo="Órdenes de pago" subtitulo="Pagos a proveedores con sus retenciones">
        <button className="btn btn-primario" onClick={() => setNueva({})}><Icono nombre="mas" /> Nueva orden de pago</button>
      </Encabezado>

      <div className="barra-filtros">
        <select value={filtros.proveedorId} onChange={filtrar('proveedorId')}>
          <option value="">Todos los proveedores</option>
          {proveedores.map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
        </select>
        <label className="campo-linea">Desde <input type="date" value={filtros.desde} onChange={filtrar('desde')} /></label>
        <label className="campo-linea">Hasta <input type="date" value={filtros.hasta} onChange={filtrar('hasta')} /></label>
        {hayFiltros && <button className="btn btn-enlace" onClick={() => setFiltros(FILTROS_VACIOS)}>Limpiar</button>}
      </div>

      {!ordenes ? <Cargando /> : (
        <>
          <div className="indicadores">
            <Indicador titulo="Pagado" valor={pesos(suma('totalMedios'))} detalle={`${vigentes.length} ${vigentes.length === 1 ? 'orden vigente' : 'órdenes vigentes'}`} icono="ordenesPago" tono="violeta" />
            <Indicador titulo="Retenido" valor={pesos(suma('totalRetenciones'))} icono="comprobantes" />
            <Indicador titulo="Anticipos sin aplicar" valor={pesos(suma('saldo'))} icono="cuentaCorriente" tono="verde" />
          </div>

          <div className="tarjeta sin-relleno">
            <div className="tabla-scroll">
              <table>
                <thead>
                  <tr>
                    <th>Número</th><th>Fecha</th><th>Proveedor</th><th className="num">Medios</th><th className="num">Retenciones</th>
                    <th className="num">Total</th><th>Estado</th><th></th>
                  </tr>
                </thead>
                <tbody>
                  {ordenes.map((o) => (
                    <Fragment key={o.id}>
                      <tr className={`fila-clic ${o.anulada ? 'fila-apagada' : ''}`} onClick={() => setAbierta(abierta === o.id ? null : o.id)}>
                        <td className="celda-principal">{numeroOrden(o.numero)}</td>
                        <td>{fechaCorta(o.fecha)}</td>
                        <td>{o.proveedor}</td>
                        <td className="num">{pesos(o.totalMedios)}</td>
                        <td className="num">{o.totalRetenciones ? pesos(o.totalRetenciones) : '—'}</td>
                        <td className="num celda-principal">{pesos(o.total)}</td>
                        <td>
                          {o.anulada ? <Etiqueta tono="gris">Anulada</Etiqueta>
                            : o.saldo > 0 ? <Etiqueta tono="azul">Anticipo {pesos(o.saldo)}</Etiqueta>
                              : <Etiqueta tono="verde">Emitida</Etiqueta>}
                        </td>
                        <td className="num texto-suave">{abierta === o.id ? '▲' : '▼'}</td>
                      </tr>
                      {abierta === o.id && (
                        <tr className="fila-detalle"><td colSpan={8}><DetalleOrden id={o.id} onCambio={cargar} /></td></tr>
                      )}
                    </Fragment>
                  ))}
                  {ordenes.length === 0 && <Vacio columnas={8}>{hayFiltros ? 'No hay órdenes con esos filtros' : 'Todavía no hay órdenes de pago'}</Vacio>}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      {nueva && (
        <NuevaOrdenPago proveedorId={nueva.proveedorId} onCerrar={() => setNueva(null)} onEmitida={cargar} />
      )}
    </>
  )
}

function DetalleOrden({ id, onCambio }) {
  const avisar = useAvisos()
  const [o, setO] = useState(null)
  const [anulando, setAnulando] = useState(false)
  const [certificado, setCertificado] = useState(null)

  const cargar = () => api.ordenPago(id).then(setO).catch((e) => avisar(e.message, 'error'))
  useEffect(() => { cargar() }, [id])
  const recargar = () => { cargar(); onCambio() }

  if (!o) return <Cargando />

  const anular = async (motivo) => {
    try {
      await api.anularOrdenPago(o.id, motivo, o.rowVersion)
    } catch (e) {
      if (e.status === 409) { setAnulando(false); avisarError(avisar, e, recargar); return }
      throw e
    }
    avisar(`Orden de pago ${numeroOrden(o.numero)} anulada`)
    setAnulando(false)
    recargar()
  }

  return (
    <>
      <div className="detalle-bloques">
        <div>
          <h4>Medios de pago</h4>
          <table className="tabla-compacta">
            <tbody>
              {o.medios.map((m) => (
                <tr key={m.id}>
                  <td>
                    {MEDIOS_PAGO_PROVEEDOR[m.medio]}
                    {esCheque(m.medio) && <div className="texto-suave">{m.banco} Nº {m.numeroCheque}{m.fechaPagoCheque ? ` · pago ${fechaCorta(m.fechaPagoCheque)}` : ''}</div>}
                    {m.referencia && <div className="texto-suave">{m.referencia}</div>}
                  </td>
                  <td className="num">{pesos(m.importe)}</td>
                </tr>
              ))}
              {o.medios.length === 0 && <Vacio columnas={2}>Sin medios (cancelada con créditos y retenciones)</Vacio>}
            </tbody>
          </table>
        </div>

        <div>
          <h4>Retenciones</h4>
          <table className="tabla-compacta">
            <tbody>
              {o.retenciones.map((r) => (
                <tr key={r.id}>
                  <td>
                    {IMPUESTOS_RETENCION[r.impuesto]} · {r.codigo} {r.concepto}
                    <div className="texto-suave">Base {pesos(r.basePago)}{r.alicuota ? ` · ${porcentaje(r.alicuota)}` : ''}</div>
                  </td>
                  <td className="num">{r.importe > 0 ? pesos(r.importe) : <span className="texto-suave">No corresponde</span>}</td>
                  <td>
                    {r.numeroCertificado && (
                      <button className="btn btn-enlace" onClick={() => setCertificado(r.id)}>Cert. {numeroOrden(r.numeroCertificado)}</button>
                    )}
                  </td>
                </tr>
              ))}
              {o.retenciones.length === 0 && <Vacio columnas={3}>Sin retenciones</Vacio>}
            </tbody>
          </table>
        </div>

        <div>
          <h4>Comprobantes cancelados</h4>
          <table className="tabla-compacta">
            <tbody>
              {o.imputaciones.map((i) => (
                <tr key={i.id}><td>{i.comprobanteDebito}</td><td>{fechaCorta(i.fecha)}</td><td className="num">{pesos(i.importe)}</td></tr>
              ))}
              {o.imputaciones.length === 0 && <Vacio columnas={3}>{o.anulada ? 'Imputaciones revertidas al anular' : 'Ninguno (anticipo)'}</Vacio>}
            </tbody>
          </table>
          {o.saldo > 0 && !o.anulada && <p className="nota texto-suave espacio-arriba">Anticipo disponible: {pesos(o.saldo)}</p>}
        </div>
      </div>

      {o.observaciones && <p className="texto-suave">{o.observaciones}</p>}
      {o.anulada ? (
        <div className="alerta alerta-aviso espacio-arriba">Anulada el {fecha(o.fechaAnulacion)}: {o.motivoAnulacion}</div>
      ) : (
        <div className="acciones espacio-arriba">
          <button className="btn btn-secundario btn-chico" onClick={() => setAnulando(true)}>Anular orden</button>
        </div>
      )}

      {anulando && (
        <ModalAnulacion
          titulo={`Anular orden de pago ${numeroOrden(o.numero)}`}
          descripcion="Los comprobantes que pagaba vuelven a quedar pendientes, se descuenta del acumulado de Ganancias del mes y los certificados quedan anulados. Las notas de crédito y anticipos anteriores aplicados en la orden siguen aplicados."
          onConfirmar={anular}
          onCerrar={() => setAnulando(false)} />
      )}
      {certificado && <CertificadoRetencion retencionId={certificado} onCerrar={() => setCertificado(null)} />}
    </>
  )
}
