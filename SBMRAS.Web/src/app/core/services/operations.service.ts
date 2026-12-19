import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { PagedResult, QueryParams } from '../models/api.models';
import {
  BloodStockItem,
  BloodStockUpdate,
  Facility,
  ResourceInventoryItem,
  ResourceInventoryUpdate,
} from '../models/operations.models';
import { ApiService } from './api.service';

@Injectable({ providedIn: 'root' })
export class OperationsService {
  private readonly api = inject(ApiService);

  searchFacilities(query: QueryParams = {}): Observable<PagedResult<Facility>> {
    return this.api.getPaged<Facility>('facilities', query);
  }

  getResourceInventory(facilityId: number): Observable<ResourceInventoryItem[]> {
    return this.api.get<ResourceInventoryItem[]>(`facilities/${facilityId}/resources`);
  }

  submitResourceUpdate(facilityId: number, update: ResourceInventoryUpdate): Observable<unknown> {
    return this.api.post<unknown>(`facilities/${facilityId}/resources/updates`, update);
  }

  getBloodStock(facilityId: number): Observable<BloodStockItem[]> {
    return this.api.get<BloodStockItem[]>(`facilities/${facilityId}/blood-stock`);
  }

  submitBloodStockUpdate(facilityId: number, update: BloodStockUpdate): Observable<unknown> {
    return this.api.post<unknown>(`facilities/${facilityId}/blood-stock/updates`, update);
  }

  confirmBloodStock(facilityId: number, inventoryIds: number[]): Observable<unknown> {
    return this.api.post<unknown>(`facilities/${facilityId}/blood-stock/confirm`, { inventoryIds });
  }
}
