import { Box, Button, Card, MenuItem, TextField, Typography } from '@mui/material';
import type { DesktopApi } from '../../../shared/desktop-api';
import { consoleIds } from '../../../domain/games';
import type { ConsoleId } from '../../../domain/games';
import { noChoices, recommendedQuality } from '../../../domain/settings';
import type { GeneralChoices, Settings } from '../../../domain/settings';
import { platformNames } from '../app/games';
import type { Run } from '../integration/useDesktopState';

type Option = { value: number | boolean | string; label: string };

const volumes = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 125, 150, 200];
export const generalRows: { key: keyof GeneralChoices; label: string; detail: string; options: Option[]; except?: ConsoleId; console?: ConsoleId; separate?: ConsoleId }[] = [
  { key: 'volume', label: 'Volume', detail: 'Acima de 100%, o som pode distorcer.', options: volumes.map(value => ({ value, label: value + '%' })) },
  { key: 'muted', label: 'Som ao abrir', detail: 'Escolha se o jogo começa mudo.', options: [{ value: false, label: 'Com som' }, { value: true, label: 'Sem som' }] },
  { key: 'stretch', label: 'Formato da imagem', detail: 'Preencher pode deformar a imagem.', options: [{ value: false, label: 'Proporção normal' }, { value: true, label: 'Preencher' }] },
  { key: 'vsync', label: 'Sincronia vertical', detail: 'Evita cortes na imagem e pode atrasar os comandos.', options: [{ value: true, label: 'Ligada' }, { value: false, label: 'Desligada' }] },
  { key: 'pauseUnfocused', label: 'Pausar ao trocar de janela', detail: 'O jogo continua quando você volta para ele.', options: [{ value: true, label: 'Sim' }, { value: false, label: 'Não' }] },
  { key: 'resolution', label: 'Resolução interna', detail: 'Mais nitidez, com mais uso da placa de vídeo.', except: 'snes',
    options: [100, 150, 200, 300, 400].map(value => ({ value, label: value === 100 ? 'Original' : (value / 100).toLocaleString('pt-BR') + '× a original' })) },
  { key: 'textureFilter', label: 'Filtro de texturas', detail: 'Melhora o chão e as paredes vistos de lado. No PS3, causa defeitos em alguns jogos e precisa ser escolhido na coluna dele.', except: 'snes', separate: 'ps3',
    options: [0, 2, 4, 8, 16].map(value => ({ value, label: value ? value + '×' : 'Original' })) },
  { key: 'sharpen', label: 'Realce de nitidez', detail: 'Deixa os contornos mais definidos. No PS3, age ao ampliar a imagem.', except: 'snes', options: [{ value: true, label: 'Ligado' }, { value: false, label: 'Desligado' }] },
  { key: 'showFps', label: 'Mostrar FPS', detail: 'Quadros por segundo no canto da tela.', except: 'snes', options: [{ value: true, label: 'Sim' }, { value: false, label: 'Não' }] },
  { key: 'screenFilter', label: 'Filtro de tela', detail: 'Imita uma TV antiga ou suaviza os contornos dos desenhos.', console: 'snes',
    options: [{ value: 'none', label: 'Sem filtro' }, { value: 'curved', label: 'TV antiga curva' }, { value: 'flat', label: 'TV antiga plana' }, { value: 'smooth', label: 'Contornos suaves' }] },
];

export function GeneralCard({ settings, disabled, run, desktop }: { settings: Settings; disabled: boolean; run: Run; desktop?: DesktopApi }) {
  const columns: { id: ConsoleId | null; name: string; inherit: string }[] = [
    { id: null, name: 'Todos', inherit: 'Padrão do emulador' },
    ...consoleIds.map(id => ({ id, name: platformNames[id], inherit: 'Igual a Todos' })),
  ];
  // The window may be on a screen with a different scale.
  const screenHeight = Math.round(window.screen.height * window.devicePixelRatio);
  const recommended = (['ps2', 'ps3'] as const).map(id => ({ id, quality: recommendedQuality(id, screenHeight), current: settings.consoleGeneral[id] ?? noChoices }));
  const applied = recommended.every(({ quality, current }) => Object.entries(quality).every(([key, value]) => current[key as keyof GeneralChoices] === value));
  return <Card component="section" aria-labelledby="general-title" sx={{ mb: 2, px: 3, py: 2.5 }}>
    <Typography id="general-title" variant="h2">Som, imagem e pausa</Typography>
    <Typography variant="body2" sx={{ color: 'text.secondary' }}>
      Escolha uma vez para todos os consoles ou mude só em um. Vale a partir da próxima abertura de um jogo.
    </Typography>
    <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 1.5, mt: 1.5 }}>
      <Button variant="outlined" size="small" disabled={disabled || applied} onClick={() => run(async () => {
        for (const { id, quality, current } of recommended) await desktop!.setGeneral(id, { ...current, ...quality });
      })}>{applied ? 'Qualidade recomendada em uso' : 'Usar qualidade recomendada'}</Button>
      <Typography variant="caption" sx={{ flex: 1, minWidth: 260, color: 'text.secondary' }}>
        Ajusta a imagem do PS2 e do PS3 para a sua tela. Se um jogo ficar lento, diminua a resolução interna.
      </Typography>
    </Box>
    <Box sx={{ overflowX: 'auto', mt: 1.5 }}>
      <Box component="table" sx={{ width: '100%', minWidth: 780, borderCollapse: 'collapse', '& th, & td': { py: 1, pr: 1.25, textAlign: 'left', borderTop: 1, borderColor: 'divider' }, '& thead th, & thead td': { border: 0, fontSize: 12 } }}>
        <thead><tr><td/>{columns.map(({ name }) => <th key={name} scope="col">{name}</th>)}</tr></thead>
        <tbody>
          {generalRows.map(({ key, label, detail, options, except, console: only, separate }) => <tr key={key}>
            <Box component="th" scope="row" sx={{ width: '26%' }}>
              <Typography sx={{ fontSize: 13, fontWeight: 600 }}>{label}</Typography>
              <Typography variant="caption" sx={{ color: 'text.secondary', fontWeight: 400 }}>{detail}</Typography>
            </Box>
            {columns.map(({ id, name, inherit }) => {
              if (only ? id !== only : id && id === except) return <td key={name}><Typography variant="caption" sx={{ pl: 1.75, color: 'text.secondary' }}>Não se aplica</Typography></td>;
              const choices = (id ? settings.consoleGeneral[id] : settings.general) ?? noChoices;
              return <td key={name}>
                <TextField select fullWidth size="small" disabled={disabled} value={String(choices[key])}
                  slotProps={{ htmlInput: { 'aria-label': label + ', ' + name }, input: { sx: { fontSize: 13 } } }}
                  onChange={event => {
                    const value = options.find(option => String(option.value) === event.target.value)?.value ?? null;
                    run(() => desktop!.setGeneral(id, { ...choices, [key]: value }));
                  }}>
                  <MenuItem value="null">{id && (id === separate || id === only) ? 'Padrão do emulador' : inherit}</MenuItem>
                  {options.map(option => <MenuItem key={String(option.value)} value={String(option.value)}>{option.label}</MenuItem>)}
                </TextField>
              </td>;
            })}
          </tr>)}
        </tbody>
      </Box>
    </Box>
    <Typography variant="caption" component="p" sx={{ mt: 1, color: 'text.secondary' }}>
      Para mudar só um jogo, abra os detalhes dele na biblioteca. Um jogo com configuração própria no PCSX2 ou no RPCS3 continua com a dele.
    </Typography>
  </Card>;
}
