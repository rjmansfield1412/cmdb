import { request, toQueryString } from './client'
import type { CatalogUsage, Product, ProductInput, ProductType } from './types'

const base = '/api/catalog/products'

export const listProducts = (type?: ProductType, signal?: AbortSignal) =>
  request<Product[]>('GET', `${base}${toQueryString({ type })}`, undefined, signal)
export const getProductUsage = (id: string, signal?: AbortSignal) => request<CatalogUsage>('GET', `${base}/${id}/usage`, undefined, signal)
export const createProduct = (input: ProductInput) => request<Product>('POST', base, input)
export const updateProduct = (id: string, input: ProductInput) => request<Product>('PUT', `${base}/${id}`, input)
export const deleteProduct = (id: string) => request<void>('DELETE', `${base}/${id}`)
