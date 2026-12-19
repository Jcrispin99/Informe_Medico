/** Al final de toda pantalla: de quién es y quién lo hizo. */
export function Pie() {
  return (
    <footer className="pie">
      <span>© {new Date().getFullYear()} InfMen. Todos los derechos reservados.</span>{' '}
      <span>Desarrollado por <a href="https://ikoodev.com" target="_blank" rel="noopener">ikoodev.com</a></span>
    </footer>
  );
}
