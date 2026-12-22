import type { YearView } from '../../api/year'
import { highestStack, isLongRun, isNumbered, yearMonths } from './yearDays'

/** One thing to draw. Sizes are in tenths of a millimetre on A4, and A3 only makes them larger. */
export type PosterShape =
  | { kind: 'box'; x: number; y: number; width: number; height: number; color: string }
  | { kind: 'gap'; x: number; y: number; width: number; height: number; color: string }
  | { kind: 'text'; x: number; y: number; size: number; weight: number; text: string; color: string }

export interface PosterTexts {
  title: string
  /** Under the title. */
  counts: string
  monthName: (month: string) => string
  legend: { eaten: string; burned: string; longRun: string; gap: string }
  /** Such as a note that the data is made up. */
  footer: string | null
}

export const posterWidth = 2100
export const posterHeight = 2970
export const posterFont = '"Bricolage Grotesque Variable", system-ui, sans-serif'

/** The light colours of the app. Paper is always light. */
export const posterColors = {
  ink: '#17357f',
  line: '#c3d1ef',
  eaten: '#d2392a',
  burned: '#17357f',
  longRun: '#a9c1f5',
}

const margin = 150
const firstDay = margin + 130
const gridTop = 520
const gridBottom = 2690

/** The same shapes become the picture and the printed page, so the two cannot differ. */
export function drawPoster(view: YearView, texts: PosterTexts): PosterShape[] {
  const { ink, line, eaten, burned, longRun } = posterColors
  const shapes: PosterShape[] = [
    { kind: 'text', x: margin, y: 290, size: titleSize(texts.title), weight: 700, text: texts.title, color: ink },
    { kind: 'text', x: margin, y: 375, size: 38, weight: 400, text: texts.counts, color: ink },
  ]

  const months = yearMonths(view)
  const highest = highestStack(view.days)
  const rowHeight = (gridBottom - gridTop) / months.length
  const columnWidth = (posterWidth - margin - firstDay) / 31
  const stackWidth = columnWidth * 0.39
  const stackRoom = rowHeight * 0.86

  months.forEach(({ month, days }, row) => {
    const floor = gridTop + (row + 1) * rowHeight
    shapes.push(
      { kind: 'text', x: margin, y: floor - 4, size: 42, weight: 700, text: texts.monthName(month), color: ink },
      { kind: 'box', x: firstDay, y: floor, width: columnWidth * days.length, height: 3, color: line },
    )
    days.forEach((day, column) => {
      if (!day) return
      const left = firstDay + column * columnWidth + columnWidth * 0.1
      const sides = [
        { kcal: day.eaten, color: eaten },
        { kcal: day.burned, color: isLongRun(day) ? longRun : burned },
      ]
      sides.forEach(({ kcal, color }, side) => {
        const x = left + side * (stackWidth + columnWidth * 0.02)
        const height = kcal === null ? stackRoom * 0.45 : (kcal / highest) * stackRoom
        const box = { x, y: floor - height, width: stackWidth, height }
        shapes.push(kcal === null ? { kind: 'gap', ...box, color: ink } : { kind: 'box', ...box, color })
      })
    })
  })

  for (let day = 1; day <= 31; day++) {
    if (!isNumbered(day)) continue
    const x = firstDay + (day - 1) * columnWidth + columnWidth * 0.1
    shapes.push({ kind: 'text', x, y: gridTop - 8, size: 26, weight: 400, text: String(day), color: ink })
  }

  const legend = [
    { kind: 'box', color: eaten, text: texts.legend.eaten },
    { kind: 'box', color: burned, text: texts.legend.burned },
    { kind: 'box', color: longRun, text: texts.legend.longRun },
    { kind: 'gap', color: ink, text: texts.legend.gap },
  ] as const
  let x = margin
  for (const { kind, color, text } of legend) {
    shapes.push(
      { kind, x, y: 2766, width: 20, height: 34, color },
      { kind: 'text', x: x + 32, y: 2796, size: 34, weight: 400, text, color: ink },
    )
    // Nothing can measure text here, so this leaves a little more than the widest letters need.
    x += 32 + text.length * 17.5 + 44
  }

  shapes.push({ kind: 'text', x: margin, y: 2868, size: 34, weight: 700, text: 'BodyStack', color: ink })
  if (texts.footer) {
    shapes.push({ kind: 'text', x: margin + 190, y: 2868, size: 34, weight: 400, text: texts.footer, color: ink })
  }
  return shapes
}

/** "2026" can be huge, and a range of months has to fit the width. */
function titleSize(title: string): number {
  return Math.min(200, (posterWidth - 2 * margin) / (title.length * 0.56))
}

/** A picture for A3 at 200 dots per inch, or A4 at 280. */
const pixelsPerUnit = 1.1

export async function paintPoster(shapes: PosterShape[]): Promise<Blob> {
  const canvas = document.createElement('canvas')
  canvas.width = posterWidth * pixelsPerUnit
  canvas.height = posterHeight * pixelsPerUnit
  const context = canvas.getContext('2d')
  if (!context) throw new Error('This browser cannot draw pictures.')

  // Canvas does not wait for fonts by itself. The letters choose which parts of the font are needed.
  const letters = shapes.map(shape => (shape.kind === 'text' ? shape.text : '')).join('')
  await Promise.all([400, 700].map(weight => document.fonts.load(`${weight} 40px ${posterFont}`, letters)))

  context.fillStyle = '#fff'
  context.fillRect(0, 0, canvas.width, canvas.height)
  context.scale(pixelsPerUnit, pixelsPerUnit)
  for (const shape of shapes) {
    context.fillStyle = shape.color
    if (shape.kind === 'text') {
      context.font = `${shape.weight} ${shape.size}px ${posterFont}`
      context.fillText(shape.text, shape.x, shape.y)
    } else if (shape.kind === 'box') {
      context.fillRect(shape.x, shape.y, shape.width, shape.height)
    } else {
      context.strokeStyle = shape.color
      context.lineWidth = 2
      context.setLineDash([7, 5])
      context.strokeRect(shape.x + 1, shape.y + 1, shape.width - 2, shape.height - 2)
    }
  }

  return new Promise((resolve, reject) =>
    canvas.toBlob(blob => (blob ? resolve(blob) : reject(new Error('The picture is empty.'))), 'image/png'),
  )
}
