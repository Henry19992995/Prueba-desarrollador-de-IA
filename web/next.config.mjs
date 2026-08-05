/** @type {import('next').NextConfig} */
const nextConfig = {
  reactStrictMode: true,
  // Sin `output: 'export'` a proposito: las paginas leen NEXT_PUBLIC_*
  // en runtime del cliente (fetch en el navegador), no necesitan SSR
  // contra el backend, asi que un build estandar alcanza y evita el
  // problema clasico de Docker Compose (el contenedor no puede resolver
  // "localhost:8080" del host durante el server-side render).
  // `standalone` empaqueta el server con sus dependencias: la imagen
  // Docker no necesita node_modules completo (ver web/Dockerfile).
  output: "standalone",
  agentRules: false,
};

export default nextConfig;
