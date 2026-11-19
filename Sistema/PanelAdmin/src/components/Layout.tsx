import React, { useState } from 'react';
import { Sidebar, ScreenTab } from './Sidebar';
import { Header } from './Header';
import { UsuarioDTO, ReporteDTO } from '../types';
import { useIsMobile } from '../hooks/useIsMobile';

interface LayoutProps {
  currentTab: ScreenTab;
  onSelectTab: (tab: ScreenTab) => void;
  currentUser: UsuarioDTO | null;
  onLogout: () => void;
  reportes: ReporteDTO[];
  onRefresh: () => void;
  isRefreshing?: boolean;
  onSelectReporte?: (reporteId: number) => void;
  children: React.ReactNode;
}

export const Layout: React.FC<LayoutProps> = ({
  currentTab,
  onSelectTab,
  currentUser,
  onLogout,
  reportes,
  onRefresh,
  isRefreshing = false,
  onSelectReporte,
  children,
}) => {
  const [isCollapsed, setIsCollapsed] = useState<boolean>(() => {
    try {
      return localStorage.getItem('arje_sidebar_collapsed') === 'true';
    } catch {
      return false;
    }
  });
  const isMobile = useIsMobile();
  const [isMobileNavOpen, setIsMobileNavOpen] = useState(false);

  const handleToggleCollapse = () => {
    setIsCollapsed((prev) => {
      const next = !prev;
      try {
        localStorage.setItem('arje_sidebar_collapsed', String(next));
      } catch {}
      return next;
    });
  };

  return (
    <div style={{ display: 'flex', minHeight: '100vh', width: '100%' }}>
      {/* Sidebar fijo a la izquierda con animación de contraer (Figma Comentario #2) */}
      <Sidebar
        currentTab={currentTab}
        onSelectTab={onSelectTab}
        currentUser={currentUser}
        onLogout={onLogout}
        isCollapsed={isCollapsed}
        onToggleCollapse={handleToggleCollapse}
        isMobile={isMobile}
        isMobileOpen={isMobileNavOpen}
        onCloseMobile={() => setIsMobileNavOpen(false)}
      />

      {/* Backdrop del drawer móvil: cierra la barra lateral al tocar fuera */}
      {isMobile && isMobileNavOpen && (
        <div
          onClick={() => setIsMobileNavOpen(false)}
          style={{
            position: 'fixed',
            inset: 0,
            background: 'rgba(0,0,0,0.4)',
            zIndex: 49,
          }}
        />
      )}

      {/* Contenedor principal con Header arriba y contenido scrollable */}
      <div
        style={{
          flex: 1,
          display: 'flex',
          flexDirection: 'column',
          minWidth: 0,
          backgroundColor: 'var(--color-light-gray)',
          transition: 'margin 0.3s cubic-bezier(0.4, 0, 0.2, 1)',
        }}
      >
        <Header
          currentTab={currentTab}
          reportes={reportes}
          currentUser={currentUser}
          onLogout={onLogout}
          onRefresh={onRefresh}
          isRefreshing={isRefreshing}
          onSelectReporte={onSelectReporte}
          isSidebarCollapsed={isCollapsed}
          onToggleSidebar={handleToggleCollapse}
          isMobile={isMobile}
          onOpenMobileNav={() => setIsMobileNavOpen(true)}
        />

        <main
          style={{
            flex: 1,
            padding: isMobile ? '16px 16px 32px' : '24px 32px 48px',
            overflowY: 'auto',
          }}
        >
          {children}
        </main>
      </div>
    </div>
  );
};
