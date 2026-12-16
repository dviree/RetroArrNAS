import React, { useCallback, useEffect, useState } from 'react';
import { nasSettingsApi, getErrorMessage, type NasSetting } from '../../api/client';

interface Props {
  language: string;
  t: (key: string) => string;
}

const GROUPS: { key: string; title: string; text: string }[] = [
  { key: 'files', title: 'File actions', text: 'What RetroArr may move, copy, rename, trash or unpack on its own. Every step is written to files.log.' },
  { key: 'cleanup', title: 'Cleanup, trash and work folders', text: 'Leftovers, empty folders and where RetroArr works. Nothing is deleted: what goes lies in the trash. Where the trash is, and how long it keeps things, is under Settings > Media.' },
  { key: 'playstation', title: 'PlayStation', text: 'Where PS4 and PS5 games, PKGs, updates, DLC and compressed copies go, and what is renamed or merged.' },
  { key: 'switch', title: 'Switch', text: 'The merge of base game, update and DLC into one file per game.' },
  { key: 'bios', title: 'BIOS', text: 'Sorting loose BIOS files into a folder per platform. Folders already there are never touched.' },
  { key: 'system', title: 'Links and AI', text: 'Hard links across shares and the AI that names releases.' },
];

// Where the value in force comes from
const source = (s: NasSetting) => s.saved != null ? 'set here' : s.fromCompose ? 'from compose' : 'default';

const NasSettingsTab: React.FC<Props> = ({ t }) => {
  const [settings, setSettings] = useState<NasSetting[]>([]);
  const [draft, setDraft] = useState<Record<string, string>>({});
  const [passwords, setPasswords] = useState('');
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const take = (list: NasSetting[]) => {
    setSettings(list);
    setDraft(Object.fromEntries(list.map(s => [s.key, s.saved ?? ''])));
  };

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const [s, p] = await Promise.all([nasSettingsApi.get(), nasSettingsApi.getPasswords()]);
      take(s.data);
      setPasswords(p.data.text);
    } catch (e) {
      setError(getErrorMessage(e, 'Could not load the NAS settings'));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { load(); }, [load]);

  const save = async () => {
    setSaving(true);
    setError(null);
    setNotice(null);
    try {
      const resp = await nasSettingsApi.save(draft);
      await nasSettingsApi.savePasswords(passwords);
      take(resp.data);
      setNotice('Saved. Most settings are used at once; folders and timings some jobs read when they start take effect after RetroArr restarts.');
    } catch (e) {
      setError(getErrorMessage(e, 'Could not save the NAS settings'));
    } finally {
      setSaving(false);
    }
  };

  const set = (key: string) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
    setDraft(prev => ({ ...prev, [key]: e.target.value }));

  if (loading) return <div className="settings-section">{t('loading')}</div>;

  return (
    <div className="settings-section" id="nas">
      <h2>{t('settingsNas')}</h2>
      <p className="settings-description">
        The settings for what the NAS edition added: everything it does on its own. A value set here wins over the compose file; leave a field empty to use
        compose or RetroArr's default (shown in grey).
      </p>

      {error && <div className="alert alert-error">{error}</div>}
      {notice && <div className="alert alert-info">{notice}</div>}

      {GROUPS.map(group => {
        const items = settings.filter(s => s.group === group.key);
        if (items.length === 0) return null;
        return (
          <div key={group.key}>
            <h3>{group.title}</h3>
            <p className="settings-description">{group.text}</p>
            {items.map(s => (
              <div className="form-group" key={s.key}>
                <label htmlFor={`nas-${s.key}`}>{s.label} <small className="settings-hint">({s.key})</small></label>
                {s.kind === 'choice' && s.options ? (
                  <select id={`nas-${s.key}`} value={draft[s.key] ?? ''} onChange={set(s.key)} disabled={saving}>
                    <option value="">{`— ${s.fromCompose || s.default} (${s.fromCompose ? 'compose' : 'default'}) —`}</option>
                    {s.options.map(o => <option key={o} value={o}>{o}</option>)}
                  </select>
                ) : (
                  <input
                    id={`nas-${s.key}`}
                    type={s.kind === 'number' ? 'number' : 'text'}
                    step={s.kind === 'number' ? 'any' : undefined}
                    value={draft[s.key] ?? ''}
                    onChange={set(s.key)}
                    placeholder={s.fromCompose || s.default}
                    disabled={saving}
                  />
                )}
                <small className="settings-hint">
                  {s.help} In force: <strong>{s.effective || '(empty)'}</strong> ({source(s)}).
                </small>
              </div>
            ))}
            {group.key === 'files' && (
              <div className="form-group">
                <label htmlFor="nas-passwords">Archive password list <small className="settings-hint">(archive-passwords.txt)</small></label>
                <textarea
                  id="nas-passwords"
                  rows={5}
                  value={passwords}
                  onChange={e => setPasswords(e.target.value)}
                  disabled={saving}
                  spellCheck={false}
                  placeholder="[SITE.COM]"
                />
                <small className="settings-hint">
                  One password per line, tried first on a locked rar or 7z. After these RetroArr tries what the names hold,
                  such as a site tag like [SITE.COM].
                </small>
              </div>
            )}
          </div>
        );
      })}

      <button type="button" className="btn-primary" onClick={save} disabled={saving}>
        {saving ? t('saving') : t('save')}
      </button>
    </div>
  );
};

export default NasSettingsTab;
