import { Fragment, useEffect, useState } from 'react'
import { api, fecha, numero, pesos } from '../../api.js'
import { useAvisos } from '../../componentes/Avisos.jsx'
import { Campo, Cargando, Encabezado, Etiqueta, Indicador, Vacio } from '../../componentes/Comunes.jsx'
import { aFacturaDto, CamposFacturaCompra, facturaVacia } from '../../componentes/Facturacion.jsx'
import Icono from '../../componentes/Icono.jsx'
import Modal from '../../componentes/Modal.jsx'

// Compras = reposición de mercadería. Suman stock y actualizan el costo de cada producto.
// Los pagos operativos (luz, alquiler…) van en la pantalla Gastos.
// La factura del proveedor se puede cargar junto con la compra o después ("Cargar factura").
export default function Compras({ irA }) {
  const avisar = useAvisos()
  const [compras, setCompras] = useState(null)
  const [proveedores, setProveedores] = useState([])
  const [filtros, setFiltros] = useState({ desde: '', hasta: '', proveedorId: '', sinFacturar: false })
  const [nueva, setNueva] = useState(false)
  const [abierta, setAbierta] = useState(null)
  const [facturando, setFacturando] = useState(null)      // compra a la que se le carga la factura
  // true = el comercio no es Responsable Inscripto: los costos se cargan con IVA incluido
  const [costoIncluyeIva, setCostoIncluyeIva] = useState(null)

  const cargar = () => api.compras(filtros).then(setCompras).catch((e) => avisar(e.message, 'error'))
  useEffect(() => { cargar() }, [filtros])
  useEffect(() => {
    api.proveedores().then(setProveedores).catch(() => {})
    api.costoIncluyeIva().then((r) => setCostoIncluyeIva(r.costoIncluyeIva)).catch(() => {})
  }, [])

  const filtrar = (campo) => (e) => setFiltros({ ...filtros, [campo]: e.target.type === 'checkbox' ? e.target.checked : e.target.value })
  const hayFiltros = filtros.desde || filtros.hasta || filtros.proveedorId || filtros.sinFacturar
  const total = compras?.reduce((s, c) => s + c.montoTotal, 0) ?? 0

  return (
    <>
      <Encabezado titulo="Compras" subtitulo="Reposición de mercadería: suma stock y actualiza costos">
        <button className="btn btn-primario" onClick={() => setNueva(true)}><Icono nombre="mas" /> Nueva compra</button>
      </Encabezado>

      <div className="barra-filtros">
        <label className="campo-linea">Desde <input type="date" value={filtros.desde} onChange={filtrar('desde')} /></label>
        <label className="campo-linea">Hasta <input type="date" value={filtros.hasta} onChange={filtrar('hasta')} /></label>
        <select value={filtros.proveedorId} onChange={filtrar('proveedorId')}>
          <option value="">Todos los proveedores</option>
          {proveedores.map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
        </select>
        <label className="check">
          <input type="checkbox" checked={filtros.sinFacturar} onChange={filtrar('sinFacturar')} /> Sin facturar
        </label>
        {hayFiltros && <button className="btn btn-enlace" onClick={() => setFiltros({ desde: '', hasta: '', proveedorId: '', sinFacturar: false })}>Limpiar</button>}
      </div>

      {!compras ? <Cargando /> : (
        <>
          <div className="indicadores">
            <Indicador titulo="Total comprado" valor={pesos(total)} detalle={`${compras.length} ${compras.length === 1 ? 'compra' : 'compras'}`} icono="compras" tono="violeta" />
            <Indicador titulo="Compra promedio" valor={pesos(compras.length ? total / compras.length : 0)} icono="stock" />
          </div>

          <div className="tarjeta sin-relleno">
            <div className="tabla-scroll">
              <table>
                <thead><tr><th>#</th><th>Fecha</th><th>Proveedor</th><th>Remito</th><th>Factura</th><th className="num">Productos</th><th className="num">Total</th><th></th></tr></thead>
                <tbody>
                  {compras.map((c) => (
                    <Fragment key={c.id}>
                      <tr className="fila-clic" onClick={() => setAbierta(abierta === c.id ? null : c.id)}>
                        <td>{c.id}</td><td>{fecha(c.fecha)}</td>
                        <td className="celda-principal">{c.proveedor}</td>
                        <td>{c.numeroComprobante || <span className="texto-suave">—</span>}</td>
                        <td>
                          {c.factura ? c.factura : (
                            <span className="acciones">
                              <Etiqueta tono="naranja">Sin facturar</Etiqueta>
                              <button className="btn btn-enlace" onClick={(e) => { e.stopPropagation(); setFacturando(c) }}>Cargar factura</button>
                            </span>
                          )}
                        </td>
                        <td className="num">{c.items.length}</td>
                        <td className="num celda-principal">{pesos(c.montoTotal)}</td>
                        <td className="num texto-suave">{abierta === c.id ? '▲' : '▼'}</td>
                      </tr>
                      {abierta === c.id && (
                        <tr className="fila-detalle">
                          <td colSpan={8}>
                            {c.observaciones && <p className="texto-suave">{c.observaciones}</p>}
                            <table>
                              <tbody>
                                {c.items.map((i) => (
                                  <tr key={i.productoId}>
                                    <td>{i.producto}</td>
                                    <td className="num">{numero(i.cantidad)} × {pesos(i.costoUnitario)}</td>
                                    <td className="num">{pesos(i.subtotal)}</td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  ))}
                  {compras.length === 0 && <Vacio columnas={8}>{hayFiltros ? 'No hay compras con esos filtros' : 'Todavía no hay compras'}</Vacio>}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      {nueva && (
        <FormularioCompra
          costoIncluyeIva={costoIncluyeIva}
          onCerrar={() => setNueva(false)}
          onIrAProveedores={() => irA('proveedores')}
          onGuardado={(msg) => { avisar(msg); setNueva(false); cargar() }} />
      )}

      {facturando && (
        <FacturarCompra compra={facturando} costoIncluyeIva={costoIncluyeIva} onCerrar={() => setFacturando(null)}
                        onGuardado={(msg) => { avisar(msg); setFacturando(null); cargar() }} />
      )}
    </>
  )
}

/** Aviso de cómo cargar los costos según la condición de IVA del comercio (misma regla que la Api). */
function AyudaCosto({ costoIncluyeIva }) {
  if (costoIncluyeIva === null) return null
  return (
    <div className="alerta alerta-aviso">
      {costoIncluyeIva
        ? 'Cargá los costos finales, con IVA incluido: tu comercio no computa el IVA como crédito fiscal.'
        : 'Sos Responsable Inscripto: cargá los costos sin IVA. Con factura A el IVA se suma en la factura (crédito fiscal); con B o C el costo es el total.'}
    </div>
  )
}

/** Carga la factura de una compra registrada sin factura. */
function FacturarCompra({ compra, costoIncluyeIva, onCerrar, onGuardado }) {
  const [factura, setFactura] = useState(facturaVacia())
  const [error, setError] = useState('')
  const [enviando, setEnviando] = useState(false)

  const guardar = async (e) => {
    e.preventDefault()
    setError('')
    setEnviando(true)
    try {
      const f = await api.facturarCompra(compra.id, aFacturaDto(factura))
      onGuardado(`Factura ${f.numeroCompleto} cargada a la compra #${compra.id}: ${pesos(f.total)}`)
    } catch (err) {
      setError(err.message)
      setEnviando(false)
    }
  }

  return (
    <Modal titulo={`Factura de la compra #${compra.id} · ${compra.proveedor}`} onCerrar={onCerrar} ancho={680}>
      <form onSubmit={guardar} className="formulario">
        {error && <div className="alerta alerta-error">{error}</div>}
        <p className="texto-suave">Compra del {fecha(compra.fecha)} por {pesos(compra.montoTotal)}. Los importes de la factura salen de la compra; el stock no cambia.</p>
        <CamposFacturaCompra factura={factura} onChange={setFactura} montoCompra={compra.montoTotal} costoIncluyeIva={!!costoIncluyeIva} />
        <div className="modal-pie">
          <button type="button" className="btn btn-secundario" onClick={onCerrar}>Cancelar</button>
          <button className="btn btn-primario" disabled={enviando}>Cargar factura</button>
        </div>
      </form>
    </Modal>
  )
}

function FormularioCompra({ costoIncluyeIva, onCerrar, onGuardado, onIrAProveedores }) {
  const [productos, setProductos] = useState([])
  const [proveedores, setProveedores] = useState(null)
  const [proveedorId, setProveedorId] = useState('')
  const [comprobante, setComprobante] = useState('')
  const [observaciones, setObservaciones] = useState('')
  const [items, setItems] = useState([])               // [{ producto, cantidad, costoUnitario }]
  const [nuevo, setNuevo] = useState({ productoId: '', cantidad: '1', costoUnitario: '' })
  const [conFactura, setConFactura] = useState(false)
  const [factura, setFactura] = useState(facturaVacia())
  const [error, setError] = useState('')
  const [enviando, setEnviando] = useState(false)

  useEffect(() => {
    Promise.all([api.productos(), api.proveedores({ soloActivos: true })])
      .then(([prod, prov]) => { setProductos(prod); setProveedores(prov) })
      .catch((e) => setError(e.message))
  }, [])

  const total = items.reduce((s, i) => s + i.cantidad * i.costoUnitario, 0)

  const elegirProducto = (id) => {
    const p = productos.find((x) => x.id === +id)
    setNuevo({ ...nuevo, productoId: id, costoUnitario: p ? String(p.costoActual) : '' })
  }

  const agregar = () => {
    const producto = productos.find((p) => p.id === +nuevo.productoId)
    if (!producto || !(+nuevo.cantidad > 0) || nuevo.costoUnitario === '') return
    setItems([...items.filter((i) => i.producto.id !== producto.id),
              { producto, cantidad: +nuevo.cantidad, costoUnitario: +nuevo.costoUnitario }])
    setNuevo({ productoId: '', cantidad: '1', costoUnitario: '' })
  }

  const guardar = async (e) => {
    e.preventDefault()
    setError('')
    setEnviando(true)
    try {
      const compra = await api.registrarCompra({
        proveedorId: +proveedorId,
        numeroComprobante: comprobante,
        observaciones,
        items: items.map((i) => ({ productoId: i.producto.id, cantidad: i.cantidad, costoUnitario: i.costoUnitario })),
        factura: conFactura ? aFacturaDto(factura) : null
      })
      onGuardado(`Compra #${compra.id} a ${compra.proveedor} registrada: ${pesos(compra.montoTotal)} — stock actualizado`
                 + (compra.factura ? ` — factura ${compra.factura}` : ''))
    } catch (err) {
      setError(err.message)
      setEnviando(false)
    }
  }

  if (proveedores && proveedores.length === 0) {
    return (
      <Modal titulo="Nueva compra" onCerrar={onCerrar}>
        <div className="alerta">Para registrar una compra primero tenés que cargar al menos un proveedor activo.</div>
        <div className="modal-pie">
          <button type="button" className="btn btn-secundario" onClick={onCerrar}>Cancelar</button>
          <button type="button" className="btn btn-primario" onClick={onIrAProveedores}>Ir a Proveedores</button>
        </div>
      </Modal>
    )
  }

  return (
    <Modal titulo="Nueva compra de mercadería" onCerrar={onCerrar} ancho={680}>
      <form onSubmit={guardar} className="formulario">
        {error && <div className="alerta alerta-error">{error}</div>}

        <div className="grilla-2">
          <Campo etiqueta="Proveedor">
            <select value={proveedorId} onChange={(e) => setProveedorId(e.target.value)} required autoFocus>
              <option value="">Elegir proveedor…</option>
              {(proveedores ?? []).map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
            </select>
          </Campo>
          <Campo etiqueta="Nº de remito">
            <input value={comprobante} onChange={(e) => setComprobante(e.target.value)} maxLength={50} placeholder="Opcional" />
          </Campo>
        </div>

        <AyudaCosto costoIncluyeIva={costoIncluyeIva} />

        <div className="fila-agregar">
          <select value={nuevo.productoId} onChange={(e) => elegirProducto(e.target.value)}>
            <option value="">Elegir producto…</option>
            {productos.map((p) => <option key={p.id} value={p.id}>{p.codigoSku} · {p.nombre} (stock {numero(p.stockActual)})</option>)}
          </select>
          <input type="number" step="any" min="0" placeholder="Cant." title="Cantidad" value={nuevo.cantidad}
                 onChange={(e) => setNuevo({ ...nuevo, cantidad: e.target.value })} />
          <input type="number" step="0.01" min="0" placeholder={costoIncluyeIva === false ? 'Costo s/IVA' : 'Costo unit.'} title="Costo unitario" value={nuevo.costoUnitario}
                 onChange={(e) => setNuevo({ ...nuevo, costoUnitario: e.target.value })} />
          <button type="button" className="btn btn-secundario" onClick={agregar} disabled={!nuevo.productoId}>Agregar</button>
        </div>

        <table>
          <thead><tr><th>Producto</th><th className="num">Cant.</th><th className="num">Costo unit.</th><th className="num">Subtotal</th><th></th></tr></thead>
          <tbody>
            {items.map((i) => (
              <tr key={i.producto.id}>
                <td>{i.producto.nombre}</td><td className="num">{numero(i.cantidad)}</td>
                <td className="num">{pesos(i.costoUnitario)}</td><td className="num">{pesos(i.cantidad * i.costoUnitario)}</td>
                <td><button type="button" className="btn-icono peligro" onClick={() => setItems(items.filter((x) => x !== i))}><Icono nombre="cerrar" tamano={16} /></button></td>
              </tr>
            ))}
            {items.length === 0 && <Vacio columnas={5}>Agregá los productos comprados</Vacio>}
          </tbody>
        </table>

        <Campo etiqueta="Observaciones">
          <input value={observaciones} onChange={(e) => setObservaciones(e.target.value)} maxLength={500} placeholder="Opcional" />
        </Campo>
        <label className="check">
          <input type="checkbox" checked={conFactura} onChange={(e) => setConFactura(e.target.checked)} />
          Cargar ahora la factura del proveedor
        </label>
        {conFactura && (
          <CamposFacturaCompra factura={factura} onChange={setFactura} montoCompra={total} costoIncluyeIva={!!costoIncluyeIva} />
        )}

        <p className="texto-suave">Al registrar, se suma el stock y el costo de cada producto pasa a ser el de esta compra.</p>

        <div className="modal-pie">
          <strong className="total-modal">Total {pesos(total)}</strong>
          <button type="button" className="btn btn-secundario" onClick={onCerrar}>Cancelar</button>
          <button className="btn btn-primario" disabled={!items.length || !proveedorId || enviando}>Registrar compra</button>
        </div>
      </form>
    </Modal>
  )
}
