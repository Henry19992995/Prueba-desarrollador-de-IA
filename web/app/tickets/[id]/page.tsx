"use client";

import { useCallback, useEffect, useState } from "react";
import { useParams } from "next/navigation";
import { ApiError, obtenerTicket } from "@/lib/api";
import type { TicketDto } from "@/lib/types";
import { BadgePrioridad, formatearFecha, tituloDesdeEnum } from "@/lib/ui";

export default function FichaTicketPage() {
  const { id } = useParams<{ id: string }>();
  const [ticket, setTicket] = useState<TicketDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [refrescando, setRefrescando] = useState(false);

  const cargar = useCallback(() => {
    setError(null);
    return obtenerTicket(id)
      .then(setTicket)
      .catch((e) =>
        setError(
          e instanceof ApiError && e.status === 404
            ? "Ese ticket no existe."
            : "No se pudo cargar el ticket.",
        ),
      );
  }, [id]);

  useEffect(() => {
    cargar();
  }, [cargar]);

  async function refrescar() {
    setRefrescando(true);
    await cargar();
    setRefrescando(false);
  }

  if (error) return <main className="contenedor"><div className="error">{error}</div></main>;
  if (!ticket) return <main className="contenedor"><p className="vacio">Cargando…</p></main>;

  const a = ticket.analisisVigente;

  return (
    <main className="contenedor">
      <h1>{ticket.numero}</h1>
      <p className="subtitulo">
        {ticket.clienteNombre} · {ticket.empresa} · {ticket.clienteEmail}
      </p>

      <div className="panel">
        <h2>Ticket</h2>
        <p style={{ margin: "0 0 8px", fontWeight: 600 }}>{ticket.asunto}</p>
        <p style={{ whiteSpace: "pre-wrap", margin: 0 }}>{ticket.descripcion}</p>
        <p style={{ color: "var(--texto-tenue)", fontSize: 13, marginTop: 14, marginBottom: 0 }}>
          Estado {tituloDesdeEnum(ticket.estado)} · creado {formatearFecha(ticket.creadoEn)}
        </p>
      </div>

      {!a && (
        <div className="panel">
          <h2>Análisis</h2>
          <p style={{ color: "var(--texto-tenue)" }}>
            Todavía no hay análisis. El agente lo procesa en segundo plano;
            puede tardar unos segundos.
          </p>
          <button onClick={refrescar} disabled={refrescando}>
            {refrescando ? "Actualizando…" : "Actualizar"}
          </button>
        </div>
      )}

      {a && (
        <>
          <div className="panel">
            <h2>Clasificación</h2>
            <div className="grilla-dos">
              <div>
                <strong>Prioridad</strong>
                <div style={{ marginTop: 6 }}>
                  <BadgePrioridad prioridad={a.prioridadSugerida} />
                  {a.notificarLider && (
                    <span className="pastilla-alerta" style={{ marginLeft: 8 }}>
                      notificar líder
                    </span>
                  )}
                </div>
                <div className="evidencia">{a.prioridadRegla}</div>
              </div>
              <div>
                <strong>Origen</strong>
                <div style={{ marginTop: 6 }}>
                  {a.origen === "LLM" ? "Modelo de IA" : "Clasificador de reglas (fallback)"}
                  {" · confianza mínima "}
                  {(a.confianzaMin * 100).toFixed(0)}%
                </div>
                {a.requiereRevision && (
                  <span className="pastilla-alerta" style={{ marginTop: 6, display: "inline-block" }}>
                    requiere revisión humana
                  </span>
                )}
              </div>
            </div>
          </div>

          <div className="panel">
            <h2>Ejes de clasificación, con evidencia citada</h2>

            <div style={{ marginBottom: 16 }}>
              <strong>Estado de ánimo:</strong> {tituloDesdeEnum(a.estadoAnimo)}
              {a.animoEvidencia && <div className="evidencia">&ldquo;{a.animoEvidencia}&rdquo;</div>}
            </div>

            <div style={{ marginBottom: 16 }}>
              <strong>Impacto operativo:</strong> {tituloDesdeEnum(a.impacto)}
              {a.impactoEvidencia && <div className="evidencia">&ldquo;{a.impactoEvidencia}&rdquo;</div>}
            </div>

            <div>
              <strong>Tipo de incidente:</strong> {tituloDesdeEnum(a.tipoIncidente)}
              {a.tipoEvidencia && <div className="evidencia">&ldquo;{a.tipoEvidencia}&rdquo;</div>}
            </div>
          </div>

          <div className="panel">
            <h2>Resumen del problema</h2>
            <p style={{ margin: 0 }}>{a.resumenEjecutivo}</p>
          </div>

          <div className="panel">
            <h2>Respuesta sugerida para el analista</h2>
            <p style={{ margin: 0, whiteSpace: "pre-wrap" }}>{a.respuestaSugerida}</p>
          </div>
        </>
      )}
    </main>
  );
}
