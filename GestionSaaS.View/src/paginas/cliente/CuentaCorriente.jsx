import { useEffect, useState } from 'react'
import { api, esDebito, fechaCorta, hoyISO, numeroOrden, pesos, TIPOS_COMPROBANTE } from '../../api.js'
import { useAvisos } from '../../componentes/Avisos.jsx'
import { Cargando, Encabezado, Etiqueta, Indicador, Vacio } from '../../componentes/Comunes.jsx'
import { EstadoComprobante } from '../../componentes/CuentaCorriente.jsx'
import Icono from '../../componentes/Icono.jsx'
import AplicarCreditos from './AplicarCreditos.jsx'
import FormularioComprobante from './FormularioComprobante.jsx'

const vencido = (c) => esDebito(c.tipo) && c.fechaVencimiento && new Date(c.fechaVencimiento).toLocaleDateString('sv') < hoyISO()

// Saldos de todos los proveedores y, al elegir uno, su cuenta corriente: movimientos, pendientes y anticipos.
export default function CuentaCorriente({ irA, parametros }) {
  const avisar = useAvisos()
  const [saldos, setSaldos] = useState(null)
  const [todos, setTodos] = useState(false)
  const [proveedorId, setProveedorId] = useState(parametros.proveedorId ?? null)

  const cargarSaldos = () => api.saldosProveedores({ incluirSinMovimientos: todos }).then(setSaldos).catch((e) => avisar(e.message, 'error'))
  useEffect(() => { cargarSaldos() }, [todos])

  if (proveedorId) {
    return <DetalleCuenta proveedorId={proveedorId} irA={irA}
                          onVolver={() => { setProveedorId(null); cargarSaldos() }} />
  }

  const suma = (campo) => saldos?.reduce((s, x) => s + x[campo], 0) ?? 0

  return (
    <>
      <Encabezado titulo="Cuenta corriente de proveedores" subtitulo="Lo que le debés a cada proveedor, lo vencido y lo que tenés a favor">
        <button className="btn btn-primario" onClick={() => irA('ordenesPago', { nueva: true })}><Icono nombre="ordenesPago" /> Nueva orden de pago</button>
      </Encabezado>

      {!saldos ? <Cargando /> : (
        <>
          <div className="indicadores">
            <Indicador titulo="Deuda con proveedores" valor={pesos(suma('deuda'))} icono="comprobantes" tono="violeta"
                       detalle={`${suma('comprobantesPendientes')} comprobantes pendientes`} />
            <Indicador titulo="Vencido" valor={pesos(suma('vencido'))} icono="alerta" tono={suma('vencido') > 0 ? 'rojo' : 'verde'} />
            <Indicador titulo="A favor (NC y anticipos)" valor={pesos(suma('aFavor'))} icono="ordenesPago" tono="verde" />
            <Indicador titulo="Saldo neto" valor={pesos(suma('saldo'))} icono="cuentaCorriente" />
          </div>

          <div className="barra-filtros">
            <label className="check">
              <input type="checkbox" checked={todos} onChange={(e) => setTodos(e.target.checked)} />
              Incluir proveedores sin movimientos
            </label>
          </div>

          <div className="tarjeta sin-relleno">
            <div className="tabla-scroll">
              <table>
                <thead>
                  <tr>
                    <th>Proveedor</th><th className="num">Pendientes</th><th className="num">Deuda</th><th className="num">A favor</th>
                    <th className="num">Saldo</th><th className="num">Vencido</th><th>Próx. vencimiento</th><th></th>
                  </tr>
                </thead>
                <tbody>
                  {saldos.map((s) => (
                    <tr key={s.proveedorId} className="fila-clic" onClick={() => setProveedorId(s.proveedorId)}>
                      <td className="celda-principal">
                        {s.proveedor} {!s.activo && <Etiqueta tono="gris">Inactivo</Etiqueta>}
                        {s.cuit && <div className="texto-suave">{s.cuit}</div>}
                      </td>
                      <td className="num">{s.comprobantesPendientes}</td>
                      <td className="num">{pesos(s.deuda)}</td>
                      <td className="num">{s.aFavor ? <span className="texto-verde">{pesos(s.aFavor)}</span> : '—'}</td>
                      <td className="num celda-principal">{pesos(s.saldo)}</td>
                      <td className="num">{s.vencido > 0 ? <span className="texto-rojo">{pesos(s.vencido)}</span> : '—'}</td>
                      <td>{fechaCorta(s.proximoVencimiento)}</td>
                      <td>
                        {s.deuda > 0 && (
                          <button className="btn btn-secundario btn-chico" onClick={(e) => { e.stopPropagation(); irA('ordenesPago', { nueva: true, proveedorId: s.proveedorId }) }}>
                            Pagar
                          </button>
                        )}
                      </td>
                    </tr>
                  ))}
                  {saldos.length === 0 && <Vacio columnas={8}>No hay proveedores con comprobantes ni pagos</Vacio>}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}
    </>
  )
}

function DetalleCuenta({ proveedorId, irA, onVolver }) {
  const avisar = useAvisos()
  const [cuenta, setCuenta] = useState(null)
  const [filtros, setFiltros] = useState({ desde: '', hasta: '' })
  const [modal, setModal] = useState(null)          // 'comprobante' | 'creditos'

  const cargar = () => api.cuentaCorriente(proveedorId, filtros).then(setCuenta).catch((e) => avisar(e.message, 'error'))
  useEffect(() => { cargar() }, [filtros])

  const filtrar = (campo) => (e) => setFiltros({ ...filtros, [campo]: e.target.value })
  const guardado = (msg) => { avisar(msg); setModal(null); cargar() }

  if (!cuenta) return <Cargando />

  const debitos = cuenta.pendientes.filter((c) => esDebito(c.tipo))
  const creditos = cuenta.pendientes.filter((c) => !esDebito(c.tipo))
  const hayCreditos = creditos.length + cuenta.anticipos.length > 0

  return (
    <>
      <Encabezado titulo={cuenta.proveedor} subtitulo="Cuenta corriente">
        <button className="btn btn-secundario" onClick={onVolver}>← Todos los proveedores</button>
        <button className="btn btn-secundario" onClick={() => setModal('comprobante')}><Icono nombre="comprobantes" /> Cargar comprobante</button>
        {hayCreditos && debitos.length > 0 && (
          <button className="btn btn-secundario" onClick={() => setModal('creditos')}>Aplicar créditos</button>
        )}
        <button className="btn btn-primario" onClick={() => irA('ordenesPago', { nueva: true, proveedorId })} disabled={debitos.length === 0 && !hayCreditos}>
          <Icono nombre="ordenesPago" /> Pagar
        </button>
      </Encabezado>

      <div className="columnas">
        <div className="tarjeta">
          <h3>Pendientes de pago</h3>
          <table className="tabla-compacta">
            <thead><tr><th>Comprobante</th><th>Vence</th><th className="num">Total</th><th className="num">Saldo</th><th></th></tr></thead>
            <tbody>
              {debitos.map((c) => (
                <tr key={c.id}>
                  <td>{TIPOS_COMPROBANTE[c.tipo]} {c.numeroCompleto}<div className="texto-suave">{fechaCorta(c.fechaEmision)}</div></td>
                  <td>{vencido(c) ? <span className="texto-rojo">{fechaCorta(c.fechaVencimiento)}</span> : fechaCorta(c.fechaVencimiento)}</td>
                  <td className="num">{pesos(c.total)}</td>
                  <td className="num celda-principal">{pesos(c.saldo)}</td>
                  <td><EstadoComprobante estado={c.estado} /></td>
                </tr>
              ))}
              {debitos.length === 0 && <Vacio columnas={5}>No hay comprobantes pendientes</Vacio>}
            </tbody>
          </table>
        </div>

        <div className="tarjeta">
          <h3>A favor</h3>
          <table className="tabla-compacta">
            <thead><tr><th>Crédito</th><th>Fecha</th><th className="num">Total</th><th className="num">Disponible</th></tr></thead>
            <tbody>
              {creditos.map((c) => (
                <tr key={`c${c.id}`}>
                  <td>{TIPOS_COMPROBANTE[c.tipo]} {c.numeroCompleto}</td><td>{fechaCorta(c.fechaEmision)}</td>
                  <td className="num">{pesos(c.total)}</td><td className="num texto-verde">{pesos(c.saldo)}</td>
                </tr>
              ))}
              {cuenta.anticipos.map((a) => (
                <tr key={`o${a.ordenPagoId}`}>
                  <td>Anticipo OP {numeroOrden(a.numero)}</td><td>{fechaCorta(a.fecha)}</td>
                  <td className="num">{pesos(a.total)}</td><td className="num texto-verde">{pesos(a.saldo)}</td>
                </tr>
              ))}
              {!hayCreditos && <Vacio columnas={4}>Sin notas de crédito ni anticipos disponibles</Vacio>}
            </tbody>
          </table>
        </div>
      </div>

      <div className="fila-titulo espacio-arriba">
        <h3>Movimientos</h3>
        <div className="barra-filtros" style={{ margin: 0 }}>
          <label className="campo-linea">Desde <input type="date" value={filtros.desde} onChange={filtrar('desde')} /></label>
          <label className="campo-linea">Hasta <input type="date" value={filtros.hasta} onChange={filtrar('hasta')} /></label>
          {(filtros.desde || filtros.hasta) && <button className="btn btn-enlace" onClick={() => setFiltros({ desde: '', hasta: '' })}>Limpiar</button>}
        </div>
      </div>

      <div className="tarjeta sin-relleno">
        <div className="tabla-scroll">
          <table>
            <thead><tr><th>Fecha</th><th>Tipo</th><th>Número</th><th className="num">Debe</th><th className="num">Haber</th><th className="num">Saldo</th></tr></thead>
            <tbody>
              {filtros.desde && (
                <tr className="fila-saldo"><td colSpan={5}>Saldo anterior al {fechaCorta(filtros.desde + 'T00:00')}</td><td className="num">{pesos(cuenta.saldoAnterior)}</td></tr>
              )}
              {cuenta.movimientos.map((m, i) => (
                <tr key={i} className={m.ordenPagoId ? 'fila-clic' : ''}
                    onClick={m.ordenPagoId ? () => irA('ordenesPago', { ordenId: m.ordenPagoId }) : undefined}>
                  <td>{fechaCorta(m.fecha)}</td>
                  <td>{m.tipo}</td>
                  <td>{m.numero}</td>
                  <td className="num">{m.debito ? pesos(m.debito) : ''}</td>
                  <td className="num">{m.credito ? pesos(m.credito) : ''}</td>
                  <td className="num celda-principal">{pesos(m.saldo)}</td>
                </tr>
              ))}
              {cuenta.movimientos.length === 0 && <Vacio columnas={6}>No hay movimientos en el período</Vacio>}
              <tr className="fila-saldo"><td colSpan={5}>Saldo {filtros.hasta ? `al ${fechaCorta(filtros.hasta + 'T00:00')}` : 'actual'}</td><td className="num">{pesos(cuenta.saldoFinal)}</td></tr>
            </tbody>
          </table>
        </div>
      </div>
      <p className="nota texto-suave espacio-arriba">Debe: facturas, notas de débito y débitos internos. Haber: notas de crédito, créditos internos y órdenes de pago (incluye retenciones).</p>

      {modal === 'comprobante' && <FormularioComprobante proveedorId={proveedorId} onCerrar={() => setModal(null)} onGuardado={guardado} />}
      {modal === 'creditos' && (
        <AplicarCreditos proveedorId={proveedorId} proveedor={cuenta.proveedor} pendientes={cuenta.pendientes} anticipos={cuenta.anticipos}
                         onCerrar={() => setModal(null)} onGuardado={guardado} />
      )}
    </>
  )
}
