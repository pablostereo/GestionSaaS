import { useState } from 'react'
import { api, centavos, esDebito, fechaCorta, numeroOrden, pesos, TIPOS_COMPROBANTE } from '../../api.js'
import Modal from '../../componentes/Modal.jsx'

/** Reparte `total` entre los saldos en orden (FIFO). Devuelve los importes como texto para los inputs. */
function repartir(saldos, total) {
  let queda = total
  return saldos.map((s) => {
    const importe = centavos(Math.min(s, queda))
    queda = centavos(queda - importe)
    return importe > 0 ? String(importe) : ''
  })
}

/**
 * Aplica notas de crédito, créditos internos o anticipos a facturas / ND pendientes, sin hacer una orden de pago.
 * Propone el reparte por antigüedad; los importes se pueden corregir. Créditos y débitos tienen que sumar lo mismo.
 */
export default function AplicarCreditos({ proveedorId, proveedor, pendientes, anticipos, onCerrar, onGuardado }) {
  const debitos = pendientes.filter((c) => esDebito(c.tipo))
  const creditos = [
    ...pendientes.filter((c) => !esDebito(c.tipo)).map((c) => ({ clave: `c${c.id}`, comprobanteId: c.id, texto: `${TIPOS_COMPROBANTE[c.tipo]} ${c.numeroCompleto}`, fecha: c.fechaEmision, saldo: c.saldo })),
    ...anticipos.map((a) => ({ clave: `o${a.ordenPagoId}`, ordenPagoId: a.ordenPagoId, texto: `Anticipo OP ${numeroOrden(a.numero)}`, fecha: a.fecha, saldo: a.saldo }))
  ]

  const proponer = () => {
    const total = Math.min(creditos.reduce((s, c) => s + c.saldo, 0), debitos.reduce((s, d) => s + d.saldo, 0))
    return { debitos: repartir(debitos.map((d) => d.saldo), total), creditos: repartir(creditos.map((c) => c.saldo), total) }
  }

  const [importes, setImportes] = useState(proponer)
  const [error, setError] = useState('')
  const [enviando, setEnviando] = useState(false)

  const totalDebitos = centavos(importes.debitos.reduce((s, v) => s + (+v || 0), 0))
  const totalCreditos = centavos(importes.creditos.reduce((s, v) => s + (+v || 0), 0))
  const cuadra = totalDebitos > 0 && totalDebitos === totalCreditos

  const cambiar = (lado, i) => (e) => setImportes({ ...importes, [lado]: importes[lado].map((v, j) => (j === i ? e.target.value : v)) })

  const guardar = async (e) => {
    e.preventDefault()
    setError('')
    setEnviando(true)
    try {
      await api.aplicarCreditos({
        proveedorId,
        fecha: null,
        comprobantes: debitos.map((d, i) => ({ comprobanteId: d.id, importe: +importes.debitos[i] || 0 })).filter((x) => x.importe > 0),
        creditos: creditos.map((c, i) => ({ comprobanteId: c.comprobanteId ?? null, ordenPagoId: c.ordenPagoId ?? null, importe: +importes.creditos[i] || 0 }))
          .filter((x) => x.importe > 0)
      })
      onGuardado(`Se aplicaron ${pesos(totalCreditos)} de créditos a ${proveedor}`)
    } catch (err) {
      setError(err.message)
      setEnviando(false)
    }
  }

  return (
    <Modal titulo={`Aplicar créditos · ${proveedor}`} onCerrar={onCerrar} ancho={760}>
      <form onSubmit={guardar} className="formulario">
        {error && <div className="alerta alerta-error">{error}</div>}
        <p className="texto-suave">Cancela facturas con notas de crédito o anticipos ya pagados, sin mover dinero. Se propone el reparto por antigüedad.</p>

        <div className="detalle-bloques">
          <div>
            <h4>Créditos disponibles</h4>
            <table className="tabla-editable tabla-compacta">
              <thead><tr><th>Crédito</th><th className="num">Disponible</th><th className="num">Aplicar</th></tr></thead>
              <tbody>
                {creditos.map((c, i) => (
                  <tr key={c.clave}>
                    <td>{c.texto}<div className="texto-suave">{fechaCorta(c.fecha)}</div></td>
                    <td className="num">{pesos(c.saldo)}</td>
                    <td><input type="number" step="0.01" min="0" max={c.saldo} value={importes.creditos[i]} onChange={cambiar('creditos', i)} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div>
            <h4>Comprobantes a cancelar</h4>
            <table className="tabla-editable tabla-compacta">
              <thead><tr><th>Comprobante</th><th className="num">Saldo</th><th className="num">Cancelar</th></tr></thead>
              <tbody>
                {debitos.map((d, i) => (
                  <tr key={d.id}>
                    <td>{TIPOS_COMPROBANTE[d.tipo]} {d.numeroCompleto}<div className="texto-suave">{d.fechaVencimiento ? `vence ${fechaCorta(d.fechaVencimiento)}` : `emitida ${fechaCorta(d.fechaEmision)}`}</div></td>
                    <td className="num">{pesos(d.saldo)}</td>
                    <td><input type="number" step="0.01" min="0" max={d.saldo} value={importes.debitos[i]} onChange={cambiar('debitos', i)} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        {!cuadra && totalDebitos + totalCreditos > 0 && (
          <div className="alerta alerta-aviso">
            Los créditos aplicados ({pesos(totalCreditos)}) tienen que ser iguales a lo cancelado ({pesos(totalDebitos)}).
          </div>
        )}

        <div className="modal-pie">
          <strong className="total-modal">Aplicar {pesos(totalCreditos)}</strong>
          <button type="button" className="btn btn-enlace" onClick={() => setImportes(proponer())}>Volver a proponer</button>
          <button type="button" className="btn btn-secundario" onClick={onCerrar}>Cancelar</button>
          <button className="btn btn-primario" disabled={!cuadra || enviando}>Aplicar</button>
        </div>
      </form>
    </Modal>
  )
}
