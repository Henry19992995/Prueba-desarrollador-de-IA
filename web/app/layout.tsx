import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "ARGOS · Triaje de tickets",
  description: "Registro y clasificación de tickets de soporte con IA.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="es">
      <body>
        <nav className="barra">
          <div className="contenedor">
            <span className="marca">ARGOS</span>
            <div className="enlaces">
              <a href="/">Bandeja</a>
              <a href="/nuevo">Nuevo ticket</a>
              <a href="/metricas">Métricas</a>
            </div>
          </div>
        </nav>
        {children}
      </body>
    </html>
  );
}
