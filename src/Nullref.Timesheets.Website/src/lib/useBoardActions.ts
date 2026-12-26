import { useMutation, useQueryClient } from '@tanstack/react-query'
import type { TimesheetListItem } from './api'
import * as api from './api'
import { successMessage, withDecision } from './boardActions'
import type { BoardAction } from './boardActions'
import { useToast } from '../components/toastContext'

type Snapshot = [readonly unknown[], unknown][]

interface Vars {
  item: TimesheetListItem
  action: BoardAction
  reason?: string
}

const AFTER = ['timesheets', 'timesheet', 'report-summary']

/**
 * Approve, reject or remind from the board. A decision moves the card at once (every cached list that holds it) and
 * puts it back with the server's own message if the server says no; a reminder changes nothing on screen.
 */
export function useBoardActions() {
  const client = useQueryClient()
  const toast = useToast()

  return useMutation({
    mutationFn: ({ item, action, reason }: Vars) => {
      switch (action) {
        case 'approve':
          if (item.approverAttestationRequired)
            throw new Error(
              'This facility asks approvers to sign. Open the timesheet and type your name to approve it.',
            )
          return api.approveTimesheet(item.timesheetId)
        case 'reject':
          return api.rejectTimesheet(item.timesheetId, reason ?? '')
        case 'remind':
          return api.remindApprover(item.timesheetId)
      }
    },
    onMutate: async ({ item, action }): Promise<{ snapshot: Snapshot }> => {
      if (action === 'remind') return { snapshot: [] }
      await client.cancelQueries({ queryKey: ['timesheets'] })
      const snapshot = client.getQueriesData<unknown>({ queryKey: ['timesheets'] })
      const status = action === 'approve' ? 'Approved' : 'Rejected'
      client.setQueriesData<unknown>({ queryKey: ['timesheets'] }, (data: unknown) =>
        data === undefined ? data : withDecision(data, item, status),
      )
      return { snapshot }
    },
    onError: (error, { item }, context) => {
      for (const [key, data] of context?.snapshot ?? []) client.setQueryData(key, data)
      const why = error instanceof Error ? error.message : 'Something went wrong.'
      toast.show(`Could not update ${item.clinicianName}'s week. ${why}`, 'error')
    },
    onSuccess: (_data, { item, action }) => toast.show(successMessage(action, item)),
    onSettled: async () => {
      await Promise.all(AFTER.map((k) => client.invalidateQueries({ queryKey: [k] })))
    },
  })
}
