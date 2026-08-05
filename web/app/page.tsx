"use client";

import { useEffect, useState } from "react";
import { ApiError, listarTickets } from "@/lib/api";
import type { TicketDto } from "@/lib/types";
import { BadgePrioridad, formatearFecha, tituloDesdeEnum } from "@/lib/ui";

export default function BandejaPage() {
  const [tickets, setTickets] = useState<TicketDto[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    listarTickets()
      .then(setTickets)
      .catch((e) =>
        setError(
          e instanceof ApiError
            ? `No se pudo conectar con la API (${e.status}). ¿Está corriendo \`make up\`?`
            : "No se pudo conectar con la API. ¿Está corriendo `make up`?",
        ),
      );
  }, []);

  return (
    <main className="contenedor">
      <h1>Bandeja priorizada</h1>
      <p className="subtitulo">
        Ordenada por prioridad (P1 primero, calculada por el agente — nunca por el LLM directamente).
      </p>

      {error && <div className="error">{error}</div>}

      {!error && tickets === null && <p className="vacio">Cargando…</p>}

      {tickets && tickets.length === 0 && (
        <div className="panel vacio">
          Todavía no hay tickets registrados.{" "}
          <a href="/nuevo">Registrar el primero</a>.
        </div>
      )}

      {tickets && tickets.length > 0 && (
        <div className="panel" style={{ padding: 0 }}>
          <table>
            <thead>
              <tr>
                <th>Prioridad</th>
                <th>Ticket</th>
                <th>Cliente</th>
                <th>Asunto</th>
                <th>Ánimo</th>
                <th>Estado</th>
                <th>Creado</th>
              </tr>
            </thead>
            <tbody>
              {tickets.map((t) => (
                <tr key={t.id}>
                  <td>
                    {t.analisisVigente ? (
                      <BadgePrioridad prioridad={t.analisisVigente.prioridadSugerida} />
                    ) : (
                      <span style={{ color: "var(--texto-tenue)" }}>—</span>
                    )}
                    {t.analisisVigente?.requiereRevision && (
                      <span className="pastilla-alerta" style={{ marginLeft: 6 }}>
                        revisar
                      </span>
                    )}
                  </td>
                  <td>
                    <a href={`/tickets/${t.id}`}>{t.numero}</a>
                  </td>
                  <td>
                    {t.clienteNombre}
                    <div style={{ color: "var(--texto-tenue)", fontSize: 12 }}>
                      {t.empresa}
                    </div>
                  </td>
                  <td>{t.asunto}</td>
                  <td>
                    {t.analisisVigente
                      ? tituloDesdeEnum(t.analisisVigente.estadoAnimo)
                      : "sin analizar"}
                  </td>
                  <td>{tituloDesdeEnum(t.estado)}</td>
                  <td style={{ color: "var(--texto-tenue)", fontSize: 13 }}>
                    {formatearFecha(t.creadoEn)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </main>
  );
}
