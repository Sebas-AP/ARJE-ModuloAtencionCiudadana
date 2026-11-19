import React from 'react';
import {
  Home,
  ClipboardList,
  Users,
  BarChart3,
  Map,
  LogOut,
  ChevronLeft,
  ChevronRight,
  PanelLeftClose,
  PanelLeftOpen,
} from 'lucide-react';
import { UsuarioDTO } from '../types';
import arjeLogoWhite from '../assets/arje-logo-white.png';
import { UserBlobatar } from './UserBlobatar';
import { isTabAllowedForRole } from '../services/roleAccess';

export type ScreenTab = 'dashboard' | 'reportes' | 'cuadrillas' | 'indicadores' | 'seguimiento' | 'mapa';

interface SidebarProps {
  currentTab: ScreenTab;
  onSelectTab: (tab: ScreenTab) => void;
  currentUser: UsuarioDTO | null;
  onLogout: () => void;
  isCollapsed?: boolean;
  onToggleCollapse?: () => void;
  isMobile?: boolean;
  isMobileOpen?: boolean;
  onCloseMobile?: () => void;
}

export const Sidebar: React.FC<SidebarProps> = ({
  currentTab,
  onSelectTab,
  currentUser,
  onLogout,
  isCollapsed = false,
  onToggleCollapse,
  isMobile = false,
  isMobileOpen = false,
  onCloseMobile,
}) => {
  // En móvil el drawer siempre se muestra expandido; el colapso es un concepto solo de escritorio
  const collapsed = isMobile ? false : isCollapsed;
  // Módulos del sistema — Panel de Administración ARJE
  const menuItems = [
    {
      id: 'dashboard' as ScreenTab,
      label: 'Inicio',
      icon: Home,
    },
    {
      id: 'reportes' as ScreenTab,
      label: 'Reportes',
      icon: ClipboardList,
    },
    {
      id: 'cuadrillas' as ScreenTab,
      label: 'Cuadrillas',
      icon: Users,
    },
    {
      id: 'indicadores' as ScreenTab,
      label: 'Indicadores',
      icon: BarChart3,
    },
    {
      id: 'mapa' as ScreenTab,
      label: 'Mapa',
      icon: Map,
    },
  ];

  const visibleMenuItems = menuItems.filter((item) =>
    isTabAllowedForRole(item.id, currentUser?.rol as string | undefined)
  );

  return (
    <aside
      style={{
        width: collapsed ? '76px' : '230px',
        background: 'var(--gradient-royal, linear-gradient(180deg, #253C96 0%, #16245C 100%))',
        color: '#FFFFFF',
        display: 'flex',
        flexDirection: 'column',
        height: '100vh',
        position: isMobile ? 'fixed' : 'sticky',
        top: 0,
        left: 0,
        zIndex: isMobile ? 200 : 50,
        boxSizing: 'border-box',
        userSelect: 'none',
        transition: isMobile ? 'transform 0.25s ease' : 'width 0.3s cubic-bezier(0.4, 0, 0.2, 1)',
        transform: isMobile ? `translateX(${isMobileOpen ? '0' : '-100%'})` : undefined,
        overflow: 'hidden',
        boxShadow: '2px 0 10px rgba(0, 0, 0, 0.1)',
      }}
    >
      {/* Header Superior con Logo y Botón de Colapsar (Figma Comentario #2) */}
      <div
        style={{
          padding: collapsed ? '24px 12px 16px' : '26px 18px 18px 22px',
          display: 'flex',
          alignItems: 'center',
          justifyContent: collapsed ? 'center' : 'space-between',
          borderBottom: '1px solid rgba(255, 255, 255, 0.1)',
          minHeight: '72px',
          boxSizing: 'border-box',
        }}
      >
        {!collapsed ? (
          <img
            src={arjeLogoWhite}
            alt="ARJE"
            style={{
              height: '36px',
              width: 'auto',
              maxWidth: '140px',
              objectFit: 'contain',
              transition: 'opacity 0.2s ease',
            }}
          />
        ) : (
          <div
            title="ARJE Sistema"
            style={{
              width: '38px',
              height: '38px',
              borderRadius: '8px',
              background: 'rgba(255, 255, 255, 0.15)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              fontWeight: 800,
              fontSize: '18px',
              color: '#FFFFFF',
              letterSpacing: '1px',
            }}
          >
            A
          </div>
        )}

        {!isMobile && onToggleCollapse && !collapsed && (
          <button
            onClick={onToggleCollapse}
            title="Contraer barra de navegación"
            style={{
              background: 'transparent',
              border: 'none',
              color: 'rgba(255, 255, 255, 0.7)',
              cursor: 'pointer',
              padding: '6px',
              borderRadius: '6px',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              transition: 'color 0.15s, background-color 0.15s',
            }}
            onMouseEnter={(e) => {
              e.currentTarget.style.color = '#FFFFFF';
              e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.1)';
            }}
            onMouseLeave={(e) => {
              e.currentTarget.style.color = 'rgba(255, 255, 255, 0.7)';
              e.currentTarget.style.backgroundColor = 'transparent';
            }}
          >
            <PanelLeftClose size={18} />
          </button>
        )}
      </div>

      {/* Menú de Navegación Oficial Figma */}
      <nav
        style={{
          flex: 1,
          padding: collapsed ? '16px 10px' : '16px 14px',
          display: 'flex',
          flexDirection: 'column',
          gap: '8px',
        }}
      >
        {visibleMenuItems.map((item) => {
          const Icon = item.icon;
          const isActive =
            currentTab === item.id ||
            (currentTab === 'seguimiento' && item.id === 'reportes') ||
            (currentTab === 'mapa' && item.id === 'dashboard');

          return (
            <button
              key={item.id}
              onClick={() => {
                onSelectTab(item.id);
                if (isMobile) onCloseMobile?.();
              }}
              title={collapsed ? item.label : undefined}
              style={{
                display: 'flex',
                alignItems: 'center',
                justifyContent: collapsed ? 'center' : 'flex-start',
                gap: '14px',
                padding: collapsed ? '12px' : '10px 16px',
                borderRadius: '8px',
                // En Figma: Gradiente Naranja #F36B2E cuando está activo, transparente si inactivo
                background: isActive
                  ? 'var(--gradient-orange, linear-gradient(180deg, #F97A3C 0%, #E85B1C 100%))'
                  : 'transparent',
                boxShadow: isActive ? '0 2px 8px rgba(243, 107, 46, 0.35)' : 'none',
                color: '#FFFFFF',
                border: 'none',
                cursor: 'pointer',
                textAlign: 'left',
                width: '100%',
                fontWeight: isActive ? 700 : 500,
                fontSize: '14.5px',
                transition: 'all 0.18s cubic-bezier(0.16, 1, 0.3, 1)',
                whiteSpace: 'nowrap',
              }}
              onMouseEnter={(e) => {
                if (!isActive) {
                  e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.12)';
                }
              }}
              onMouseLeave={(e) => {
                if (!isActive) {
                  e.currentTarget.style.backgroundColor = 'transparent';
                }
              }}
            >
              <Icon size={collapsed ? 22 : 19} color="#FFFFFF" style={{ flexShrink: 0 }} />
              {!collapsed && <span>{item.label}</span>}
            </button>
          );
        })}
      </nav>

      {/* Botón de Expandir cuando está Colapsado */}
      {collapsed && onToggleCollapse && (
        <div style={{ padding: '8px 10px', display: 'flex', justifyContent: 'center' }}>
          <button
            onClick={onToggleCollapse}
            title="Expandir barra de navegación"
            style={{
              width: '40px',
              height: '40px',
              borderRadius: '8px',
              backgroundColor: 'rgba(255, 255, 255, 0.1)',
              border: 'none',
              color: '#FFFFFF',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              cursor: 'pointer',
              transition: 'background-color 0.15s',
            }}
            onMouseEnter={(e) => (e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.2)')}
            onMouseLeave={(e) => (e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.1)')}
          >
            <PanelLeftOpen size={18} />
          </button>
        </div>
      )}

      {/* Footer del Usuario con Avatar Blobatar (droplet shape) y Logout */}
      <div
        style={{
          padding: collapsed ? '14px 10px' : '14px 16px',
          borderTop: '1px solid rgba(255, 255, 255, 0.15)',
          display: 'flex',
          alignItems: 'center',
          justifyContent: collapsed ? 'center' : 'space-between',
        }}
      >
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            gap: '10px',
            minWidth: 0,
          }}
        >
          {/* Avatar con la forma droplet de blobatar.dev */}
          <UserBlobatar
            name={currentUser?.nombre || 'Administrador'}
            size={collapsed ? 34 : 32}
            showBorder={false}
            isOnline={true}
          />

          {!collapsed && (
            <div
              style={{
                fontSize: '12px',
                color: '#FFFFFF',
                fontWeight: 600,
                maxWidth: '105px',
                whiteSpace: 'nowrap',
                overflow: 'hidden',
                textOverflow: 'ellipsis',
              }}
              title={currentUser?.nombre || 'Administrador'}
            >
              {currentUser?.nombre || 'Admin'}
            </div>
          )}
        </div>

        {!collapsed && (
          <button
            onClick={onLogout}
            title="Cerrar sesión"
            style={{
              background: 'none',
              border: 'none',
              color: 'rgba(255, 255, 255, 0.7)',
              cursor: 'pointer',
              padding: '6px',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              borderRadius: '4px',
              transition: 'all 0.15s ease',
            }}
            onMouseEnter={(e) => {
              e.currentTarget.style.color = '#FFFFFF';
              e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.1)';
            }}
            onMouseLeave={(e) => {
              e.currentTarget.style.color = 'rgba(255, 255, 255, 0.7)';
              e.currentTarget.style.backgroundColor = 'transparent';
            }}
          >
            <LogOut size={16} />
          </button>
        )}
      </div>
    </aside>
  );
};
