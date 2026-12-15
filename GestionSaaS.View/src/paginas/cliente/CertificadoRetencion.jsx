import { useEffect, useState } from 'react'
import { api, fechaCorta, IMPUESTOS_RETENCION, numeroOrden, pesos, porcentaje } from '../../api.js'
import { Cargando } from '../../componentes/Comunes.jsx'
import Icono from '../../componentes/Icono.jsx'
import Modal from '../../componentes/Modal.jsx'

/** Imprime solo el certificado: estilos.css oculta todo lo demás mientras el body tiene la clase "imprimiendo". */
function imprimir() {
  document.body.classList.add('imprimiendo')
  const limpiar = () => { document.body.classList.remove('imprimiendo'); window.removeEventListener('afterprint', limpiar) }
  window.addEventListener('afterprint', limpiar)
  window.print()
}

export default function CertificadoRetencion({ retencionId, onCerrar }) {
  const [c, setC] = useState(null)
  const [error, setError] = useState('')

  useEffect(() => { api.certificadoRetencion(retencionId).then(setC).catch((e) => setError(e.message)) }, [retencionId])

  return (
    <Modal titulo="Certificado de retención" onCerrar={onCerrar} ancho={720}>
      {error && <div className="alerta alerta-error">{error}</div>}
      {!c && !error && <Cargando />}
      {c && (
        <>
          <div className="certificado imprimible">
            {c.anulado && <div className="sello-anulado">ANULADO</div>}
            <h2>Certificado de retención Nº {numeroOrden(c.numeroCertificado)}</h2>
            <p className="texto-suave">
              Impuesto: {IMPUESTOS_RETENCION[c.impuesto]} · Fecha {fechaCorta(c.fecha)} · Orden de pago Nº {numeroOrden(c.ordenPagoNumero)}
            </p>

            <h4>Agente de retención</h4>
            <div className="datos">
              <span>Razón social</span><strong>{c.agenteRazonSocial}</strong>
              <span>CUIT</span><strong>{c.agenteCuit || '—'}</strong>
            </div>

            <h4>Sujeto retenido</h4>
            <div className="datos">
              <span>Razón social</span><strong>{c.sujetoRazonSocial}</strong>
              <span>CUIT</span><strong>{c.sujetoCuit || '—'}</strong>
              <span>Domicilio</span><strong>{c.sujetoDomicilio || '—'}</strong>
            </div>

            <h4>Cálculo</h4>
            <div className="datos">
              <span>Régimen</span><strong>{c.codigo} · {c.concepto}</strong>
              <span>Monto del pago</span><strong>{pesos(c.basePago)}</strong>
              {c.baseAcumuladaAnterior > 0 && <><span>Pagos anteriores del mes</span><strong>{pesos(c.baseAcumuladaAnterior)}</strong></>}
              {c.minimoNoSujeto > 0 && <><span>Mínimo no sujeto</span><strong>{pesos(c.minimoNoSujeto)}</strong></>}
              <span>Alícuota</span><strong>{c.alicuota ? porcentaje(c.alicuota) : 'Según escala'}</strong>
              {c.porcentajeExclusion > 0 && <><span>Exclusión</span><strong>{porcentaje(c.porcentajeExclusion)}</strong></>}
              {c.retenidoAnterior > 0 && <><span>Retenido antes en el mes</span><strong>{pesos(c.retenidoAnterior)}</strong></>}
              <span>Importe retenido</span><strong style={{ fontSize: 16 }}>{pesos(c.importe)}</strong>
            </div>

            <div className="firma"><div>Firma y aclaración del agente de retención</div></div>
          </div>

          <div className="modal-pie espacio-arriba">
            {(!c.agenteCuit || !c.sujetoCuit) && (
              <span className="texto-suave" style={{ marginRight: 'auto' }}>
                Falta el CUIT {!c.agenteCuit ? 'del comercio' : 'del proveedor'}: completalo antes de entregar el certificado.
              </span>
            )}
            <button className="btn btn-secundario" onClick={onCerrar}>Cerrar</button>
            <button className="btn btn-primario" onClick={imprimir}><Icono nombre="imprimir" /> Imprimir</button>
          </div>
        </>
      )}
    </Modal>
  )
}
