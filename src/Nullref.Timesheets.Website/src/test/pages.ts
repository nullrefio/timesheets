/** A paged response shaped like the API's `PaginatedResponseModel`, for page tests that stub `fetch`. */
export function pageOf<T>(
  items: T[],
  over: {
    pageNumber?: number
    pageSize?: number
    totalItems?: number
    sortableFields?: string[]
    order?: string | null
  } = {},
) {
  const pageSize = over.pageSize ?? 25
  const totalItems = over.totalItems ?? items.length
  return {
    items,
    search: null,
    order: over.order ?? null,
    totalItems,
    pageNumber: over.pageNumber ?? 1,
    pageSize,
    totalPages: Math.ceil(totalItems / pageSize),
    sortableFields: over.sortableFields ?? [],
    noCount: false,
    noCountLookAhead: 0,
    isLastPage: true,
  }
}
