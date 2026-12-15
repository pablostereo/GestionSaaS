import { Fragment, useEffect, useState } from 'react'
import { ALICUOTAS_IVA, api, fecha, fechaCorta, numeroOrden, pesos, porcentaje, TIPOS_COMPROBANTE, TIPOS_TRIBUTO } from '../../api.js'
import { useAvisos } from '../../componentes/Avisos.jsx'
import { Cargando, Encabezado, Vacio } from '../../componentes/Comunes.jsx'
import { avisarError, EstadoComprobante, ModalAnulacion } from '../../componentes/CuentaCorriente.jsx'
import Icono from '../../componentes/Icono.jsx'
import FormularioComprobante from './FormularioComprobante.jsx'

const FILTROS_VACIOS = { proveedorId: '', tipo: '', soloPendientes: false, desde: '', hasta: '' }

// Facturas, notas de débito / crédito y ajustes internos de proveedores.
export default function Comprobantes({ irA, parametros }) {
  const avisar = useAvisos()
  const [comprobantes, setComprobantes] = useState(null)
  const [proveedores, setProveedores] = useState([])
  const [filtros, setFiltros] = useState({ ...FILTROS_VACIOS, proveedorId: parametros.proveedorId ?? '' })
  const [abierto, setAbierto] = useState(null)       // id del comprobante desplegado
  const [nuevo, setNuevo] = useState(false)

  const cargar = () => api.comprobantes(filtros).then(setComprobantes).catch((e) => avisar(e.message, 'error'))
  useEffect(() => { cargar() }, [filtros])
  useEffect(() => { api.proveedores().then(setProveedores).catch(() => {}) }, [])

  const filtrar = (campo) => (e) => setFiltros({ ...filtros, [campo]: e.target.type === 'checkbox' ? e.target.checked : e.target.value })
  const hayFiltros = Object.entries(filtros).some(([k, v]) => v !== FILTROS_VACIOS[k])

  return (
    <>
      <Encabezado titulo="Comprobantes de proveedores" subtitulo="Facturas, notas de débito y crédito, y ajustes internos">
        <button className="btn btn-primario" onClick={() => setNuevo(true)}><Icono nombre="mas" /> Cargar comprobante</button>
      </Encabezado>

      <div className="barra-filtros">
        <select value={filtros.proveedorId} onChange={filtrar('proveedorId')}>
          <option value="">Todos los proveedores</option>
          {proveedores.map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
        </select>
        <select value={filtros.tipo} onChange={filtrar('tipo')}>
          <option value="">Todos los tipos</option>
          {Object.entries(TIPOS_COMPROBANTE).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
        </select>
        <label className="campo-linea">Desde <input type="date" value={filtros.desde} onChange={filtrar('desde')} /></label>
        <label className="campo-linea">Hasta <input type="date" value={filtros.hasta} onChange={filtrar('hasta')} /></label>
        <label className="check"><input type="checkbox" checked={filtros.soloPendientes} onChange={filtrar('soloPendientes')} /> Solo con saldo</label>
        {hayFiltros && <button className="btn btn-enlace" onClick={() => setFiltros(FILTROS_VACIOS)}>Limpiar</button>}
      </div>

      {!comprobantes ? <Cargando /> : (
        <div className="tarjeta sin-relleno">
          <div className="tabla-scroll">
            <table>
              <thead>
                <tr>
                  <th>Emisión</th><th>Proveedor</th><th>Comprobante</th><th>Vence</th>
                  <th className="num">Total</th><th className="num">Saldo</th><th>Estado</th><th></th>
                </tr>
              </thead>
              <tbody>
                {comprobantes.map((c) => (
                  <Fragment key={c.id}>
                    <tr className={`fila-clic ${c.estado === 'Anulado' ? 'fila-apagada' : ''}`} onClick={() => setAbierto(abierto === c.id ? null : c.id)}>
                      <td>{fechaCorta(c.fechaEmision)}</td>
                      <td className="celda-principal">{c.proveedor}</td>
                      <td>{TIPOS_COMPROBANTE[c.tipo]} {c.numeroCompleto}{c.compraId && <div className="texto-suave">Compra #{c.compraId}</div>}</td>
                      <td>{fechaCorta(c.fechaVencimiento)}</td>
                      <td className="num">{c.signo < 0 ? '−' : ''}{pesos(c.total)}</td>
                      <td className="num celda-principal">{c.estado === 'Anulado' ? '—' : pesos(c.saldo)}</td>
                      <td><EstadoComprobante estado={c.estado} tipo={c.tipo} /></td>
                      <td className="num texto-suave">{abierto === c.id ? '▲' : '▼'}</td>
                    </tr>
                    {abierto === c.id && (
                      <tr className="fila-detalle">
                        <td colSpan={8}>
                          <DetalleComprobante id={c.id} irA={irA} onCambio={cargar} />
                        </td>
                      </tr>
                    )}
                  </Fragment>
                ))}
                {comprobantes.length === 0 && <Vacio columnas={8}>{hayFiltros ? 'No hay comprobantes con esos filtros' : 'Todavía no hay comprobantes'}</Vacio>}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {nuevo && (
        <FormularioComprobante proveedorId={filtros.proveedorId ? +filtros.proveedorId : null} onCerrar={() => setNuevo(false)}
                               onGuardado={(msg) => { avisar(msg); setNuevo(false); cargar() }} />
      )}
    </>
  )
}

/** Detalle con imputaciones. Se pide al abrirlo (el listado no trae las imputaciones). */
function DetalleComprobante({ id, irA, onCambio }) {
  const avisar = useAvisos()
  const [c, setC] = useState(null)
  const [anulando, setAnulando] = useState(false)

  const cargar = () => api.comprobante(id).then(setC).catch((e) => avisar(e.message, 'error'))
  useEffect(() => { cargar() }, [id])
  const recargar = () => { cargar(); onCambio() }

  if (!c) return <Cargando />

  const desaplicar = async (imp) => {
    if (!confirm(`¿Desaplicar ${pesos(imp.importe)} de ${imp.comprobanteCredito} sobre ${imp.comprobanteDebito}?`)) return
    try {
      await api.desaplicarCredito(imp.id)
      avisar('Crédito desaplicado')
      recargar()
    } catch (e) { avisarError(avisar, e, recargar) }
  }

  const anular = async (motivo) => {
    try {
      await api.anularComprobante(c.id, motivo, c.rowVersion)
    } catch (e) {
      if (e.status === 409) { setAnulando(false); avisarError(avisar, e, recargar); return }
      throw e
    }
    avisar(`${TIPOS_COMPROBANTE[c.tipo]} ${c.numeroCompleto} anulada`)
    setAnulando(false)
    recargar()
  }

  return (
    <>
      <div className="detalle-bloques">
        <div>
          <h4>Importes</h4>
          <div className="resumen-importes">
            {c.netoGravado > 0 && <><span>Neto gravado</span><strong>{pesos(c.netoGravado)}</strong></>}
            {c.noGravado > 0 && <><span>No gravado</span><strong>{pesos(c.noGravado)}</strong></>}
            {c.exento > 0 && <><span>Exento</span><strong>{pesos(c.exento)}</strong></>}
            {c.alicuotas.map((a) => <Fragment key={a.alicuota}><span>IVA {ALICUOTAS_IVA[a.alicuota]} % s/ {pesos(a.baseImponible)}</span><strong>{pesos(a.importe)}</strong></Fragment>)}
            {c.tributos.map((t, i) => (
              <Fragment key={i}>
                <span>{TIPOS_TRIBUTO[t.tipo]}{t.jurisdiccion ? ` (${t.jurisdiccion})` : ''}{t.alicuota ? ` ${porcentaje(t.alicuota)}` : ''}</span>
                <strong>{pesos(t.importe)}</strong>
              </Fragment>
            ))}
            <div className="separador" />
            <span>Total</span><strong className="resumen-total">{pesos(c.total)}</strong>
          </div>
          {c.observaciones && <p className="texto-suave espacio-arriba">{c.observaciones}</p>}
          {c.fechaAnulacion && (
            <div className="alerta alerta-aviso espacio-arriba">Anulado el {fecha(c.fechaAnulacion)}: {c.motivoAnulacion}</div>
          )}
        </div>

        <div>
          <h4>Imputaciones</h4>
          <table className="tabla-compacta">
            <tbody>
              {c.imputaciones.map((i) => (
                <tr key={i.id}>
                  <td>{fechaCorta(i.fecha)}</td>
                  <td>
                    {i.comprobanteDebitoId !== c.id ? `Aplicado a ${i.comprobanteDebito}`
                      : i.ordenPagoId ? (
                        <button className="btn btn-enlace" onClick={() => irA('ordenesPago', { ordenId: i.ordenPagoId })}>OP {numeroOrden(i.ordenPagoNumero)}</button>
                      ) : i.comprobanteCredito}
                  </td>
                  <td className="num">{pesos(i.importe)}</td>
                  <td>
                    {i.comprobanteCreditoId && (
                      <button className="btn btn-enlace" onClick={() => desaplicar(i)}>Desaplicar</button>
                    )}
                  </td>
                </tr>
              ))}
              {c.imputaciones.length === 0 && <Vacio columnas={4}>Sin pagos ni créditos aplicados</Vacio>}
            </tbody>
          </table>
          {c.imputaciones.some((i) => i.ordenPagoId) && (
            <p className="nota texto-suave espacio-arriba">Los pagos de una orden se deshacen anulando la orden de pago.</p>
          )}
        </div>
      </div>

      {!c.fechaAnulacion && (
        <div className="acciones espacio-arriba">
          <button className="btn btn-secundario btn-chico" onClick={() => irA('cuentaCorriente', { proveedorId: c.proveedorId })}>Ver cuenta corriente</button>
          <button className="btn btn-secundario btn-chico" onClick={() => setAnulando(true)}
                  disabled={c.saldo !== c.total} title={c.saldo !== c.total ? 'Tiene imputaciones: desaplicalas o anulá las órdenes de pago primero' : ''}>
            Anular
          </button>
        </div>
      )}

      {anulando && (
        <ModalAnulacion
          titulo={`Anular ${TIPOS_COMPROBANTE[c.tipo]} ${c.numeroCompleto}`}
          descripcion={c.compraId ? `La compra #${c.compraId} queda sin factura: después podés cargar la correcta. El stock no cambia.` : null}
          onConfirmar={anular}
          onCerrar={() => setAnulando(false)} />
      )}
    </>
  )
}
