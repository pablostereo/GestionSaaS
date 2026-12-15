import { useState } from 'react'
import { esDebito, ESTADOS_COMPROBANTE } from '../api.js'
import { Campo, Etiqueta } from './Comunes.jsx'
import Modal from './Modal.jsx'

// Piezas compartidas por Cuenta corriente, Comprobantes y Órdenes de pago.

// En NC y créditos internos el "saldo" es lo que falta aplicar: se muestra con otras palabras
const ESTADOS_CREDITO = { Pendiente: 'Sin aplicar', Parcial: 'Aplicada en parte', Cancelado: 'Aplicada' }

export function EstadoComprobante({ estado, tipo }) {
  const e = ESTADOS_COMPROBANTE[estado] ?? { texto: estado, tono: 'gris' }
  if (tipo && !esDebito(tipo) && ESTADOS_CREDITO[estado]) return <Etiqueta tono={e.tono}>{ESTADOS_CREDITO[estado]}</Etiqueta>
  return <Etiqueta tono={e.tono}>{e.texto}</Etiqueta>
}

/**
 * Muestra el error de una operación. Si es un 409 (otro usuario modificó el registro o el número ya existe),
 * avisa y vuelve a cargar los datos para que el usuario vea el estado actual.
 */
export function avisarError(avisar, error, recargar) {
  if (error.status === 409 && recargar) {
    avisar(`${error.message} (Los datos en pantalla ya se recargaron.)`, 'error')
    recargar()
  } else {
    avisar(error.message, 'error')
  }
}

/** Pide el motivo y confirma una anulación. onConfirmar(motivo) devuelve una promesa. */
export function ModalAnulacion({ titulo, descripcion, onConfirmar, onCerrar }) {
  const [motivo, setMotivo] = useState('')
  const [error, setError] = useState('')
  const [enviando, setEnviando] = useState(false)

  const confirmar = async (e) => {
    e.preventDefault()
    setError('')
    setEnviando(true)
    try { await onConfirmar(motivo.trim()) }
    catch (err) { setError(err.message); setEnviando(false) }
  }

  return (
    <Modal titulo={titulo} onCerrar={onCerrar} ancho={480}>
      <form onSubmit={confirmar} className="formulario">
        {error && <div className="alerta alerta-error">{error}</div>}
        {descripcion && <div className="alerta alerta-aviso">{descripcion}</div>}
        <Campo etiqueta="Motivo" ayuda="Queda registrado junto con la fecha. No se borra nada.">
          <input value={motivo} onChange={(e) => setMotivo(e.target.value)} required maxLength={300} autoFocus />
        </Campo>
        <div className="modal-pie">
          <button type="button" className="btn btn-secundario" onClick={onCerrar}>Volver</button>
          <button className="btn btn-primario" disabled={!motivo.trim() || enviando}>Anular</button>
        </div>
      </form>
    </Modal>
  )
}
