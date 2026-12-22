import { useMutation, useQueryClient } from '@tanstack/react-query'
import { deleteWeight, importWeights, previewWeights, refreshIntervals, saveWeight } from '../api/bodyStackApi'
import { ApiError, problemOf } from '../api/client'
import type { WeightChange } from '../ui/check/WeightsSection'
import { connectionsKey, planKey, watchCheckKey, weightsKey } from './queries'

/** The server refuses larger files as well. */
const maxFileBytes = 256 * 1024

function send(change: WeightChange): Promise<void> {
  switch (change.kind) {
    case 'save':
      return saveWeight(change.weight)
    case 'delete':
      return deleteWeight(change.weight.date)
    case 'import':
      return importWeights(change.file)
    case 'refresh':
      return refreshIntervals()
  }
}

/** Everything that can be done to the weights, and how it went. */
export function useWeightChanges() {
  const client = useQueryClient()
  const reading = useMutation({
    mutationFn: async (file: File) => {
      if (file.size > maxFileBytes) throw new ApiError({ code: 'file_too_large' })
      return previewWeights(file)
    },
  })
  const change = useMutation({
    mutationFn: send,
    onSuccess: async (_, { kind }) => {
      if (kind === 'import') reading.reset()
      await client.invalidateQueries({ queryKey: weightsKey })
    },
    onSettled: (_, __, { kind }) => {
      void client.invalidateQueries({ queryKey: watchCheckKey })
      void client.invalidateQueries({ queryKey: planKey })
      // Fetching may have found out that the key no longer works.
      if (kind === 'refresh') void client.invalidateQueries({ queryKey: connectionsKey })
    },
  })

  return {
    request: change.variables
      ? {
          change: change.variables,
          isSending: change.isPending,
          problem: change.error ? problemOf(change.error) : null,
        }
      : null,
    chosenFile: reading.variables
      ? {
          file: reading.variables,
          preview: reading.data ?? null,
          problem: reading.error ? problemOf(reading.error) : null,
        }
      : null,
    onChange: (next: WeightChange) => change.mutate(next),
    onChooseFile: (file: File | null) => {
      if (change.variables?.kind === 'import') change.reset()
      if (file) reading.mutate(file)
      else reading.reset()
    },
  }
}
