import { RibbonIcon, type RibbonIconName } from './RibbonIcons';
import styles from './TopRibbon.module.css';

interface RibbonCommand {
  id: string;
  label: string;
  icon: RibbonIconName;
  enabled: boolean;
  active?: boolean;
  title?: string;
  onClick?: () => void;
}

export interface RibbonCommandGroup {
  id: string;
  label: string;
  commands: RibbonCommand[];
}

export interface RibbonTabDefinition {
  id: string;
  label: string;
  groups: RibbonCommandGroup[];
}

interface TopRibbonProps {
  brandTitle: string;
  brandSubtitle?: string;
  userMeta: string;
  tabs: RibbonTabDefinition[];
  activeTabId: string;
  onSelectTab: (tabId: string) => void;
  showAdminButton?: boolean;
  adminButtonActive?: boolean;
  onAdminClick?: () => void;
  onLogoutClick?: () => void;
}

export function TopRibbon({
  brandTitle,
  brandSubtitle,
  userMeta,
  tabs,
  activeTabId,
  onSelectTab,
  showAdminButton = false,
  adminButtonActive = false,
  onAdminClick,
  onLogoutClick,
}: TopRibbonProps) {
  const activeTab = tabs.find((tab) => tab.id === activeTabId) ?? tabs[0];

  return (
    <header className={styles.ribbon}>
      <div className={styles.topBar}>
        <div className={styles.brandGroup}>
          <span className={styles.brandTitle}>{brandTitle}</span>
          {brandSubtitle ? <span className={styles.brandSubtitle}>{brandSubtitle}</span> : null}
        </div>
        <div className={styles.userGroup}>
          <span className={styles.userMeta}>{userMeta}</span>
          {onLogoutClick ? (
            <button type="button" className={styles.topBarLogout} onClick={onLogoutClick}>
              Salir
            </button>
          ) : null}
        </div>
      </div>

      <div className={styles.tabRow}>
        <nav className={styles.tabsList} role="tablist" aria-label="Módulos de ArchiPlan">
          {tabs.map((tab) => {
            const isSelected = tab.id === activeTab?.id;
            return (
              <button
                key={tab.id}
                type="button"
                role="tab"
                aria-selected={isSelected}
                className={`${styles.tabButton} ${isSelected ? styles.tabButtonActive : ''}`}
                onClick={() => onSelectTab(tab.id)}
              >
                {tab.label}
              </button>
            );
          })}
        </nav>

        {showAdminButton && onAdminClick ? (
          <button
            type="button"
            className={`${styles.adminButton} ${adminButtonActive ? styles.adminButtonActive : ''}`}
            onClick={onAdminClick}
          >
            ADMIN
          </button>
        ) : null}
      </div>

      {activeTab ? (
        <div
          className={styles.commandStrip}
          role="toolbar"
          aria-label={`Comandos de ${activeTab.label}`}
        >
          {activeTab.groups.map((group) => (
            <div key={group.id} className={styles.commandGroup}>
              <div className={styles.groupButtons}>
                {group.commands.map((command) => (
                  <button
                    key={command.id}
                    type="button"
                    className={`${styles.commandButton} ${command.active ? styles.commandButtonActive : ''}`}
                    disabled={!command.enabled}
                    title={command.title}
                    onClick={command.enabled ? command.onClick : undefined}
                  >
                    <RibbonIcon name={command.icon} />
                    <span className={styles.commandLabel}>{command.label}</span>
                  </button>
                ))}
              </div>
              <span className={styles.groupFooter}>{group.label}</span>
            </div>
          ))}
        </div>
      ) : null}
    </header>
  );
}
