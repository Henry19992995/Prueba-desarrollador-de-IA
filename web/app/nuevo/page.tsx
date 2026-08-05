"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { ApiError, registrarTicket } from "@/lib/api";

const VACIO = {
  clienteNombre: "",
  clienteEmail: "",
  empresa: "",
  asunto: "",
  descripcion: "",
};

export default function NuevoTicketPage() {
  const router = useRouter();
  const [form, setForm] = useState(VACIO);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function actualizar<K extends keyof typeof VACIO>(campo: K, valor: string) {
    setForm((f) => ({ ...f, [campo]: valor }));
  }

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setEnviando(true);
    try {
      const resultado = await registrarTicket(form);
      router.push(`/tickets/${resultado.id}`);
    } catch (err) {
      setError(
        err instanceof ApiError
          ? `No se pudo registrar el ticket (${err.status}): ${err.message}`
          : "No se pudo registrar el ticket. ¿Está corriendo la API?",
      );
      setEnviando(false);
    }
  }

  return (
    <main className="contenedor" style={{ maxWidth: 640 }}>
      <h1>Nuevo ticket</h1>
      <p className="subtitulo">
        Se registra de inmediato; el análisis de IA corre aparte y aparece en la
        ficha del ticket en unos segundos (ver ADR-0002).
      </p>

      {error && <div className="error" style={{ marginBottom: 16 }}>{error}</div>}

      <form onSubmit={onSubmit} className="panel">
        <div className="grilla-dos">
          <div className="campo">
            <label htmlFor="clienteNombre">Nombre del cliente</label>
            <input
              id="clienteNombre"
              required
              value={form.clienteNombre}
              onChange={(e) => actualizar("clienteNombre", e.target.value)}
            />
          </div>
          <div className="campo">
            <label htmlFor="clienteEmail">Correo electrónico</label>
            <input
              id="clienteEmail"
              type="email"
              required
              value={form.clienteEmail}
              onChange={(e) => actualizar("clienteEmail", e.target.value)}
            />
          </div>
        </div>

        <div className="campo">
          <label htmlFor="empresa">Empresa o cuenta</label>
          <input
            id="empresa"
            required
            value={form.empresa}
            onChange={(e) => actualizar("empresa", e.target.value)}
          />
        </div>

        <div className="campo">
          <label htmlFor="asunto">Asunto</label>
          <input
            id="asunto"
            required
            maxLength={240}
            value={form.asunto}
            onChange={(e) => actualizar("asunto", e.target.value)}
          />
        </div>

        <div className="campo">
          <label htmlFor="descripcion">Descripción detallada del incidente</label>
          <textarea
            id="descripcion"
            required
            maxLength={8000}
            value={form.descripcion}
            onChange={(e) => actualizar("descripcion", e.target.value)}
          />
        </div>

        <button type="submit" disabled={enviando}>
          {enviando ? "Registrando…" : "Registrar ticket"}
        </button>
      </form>
    </main>
  );
}
