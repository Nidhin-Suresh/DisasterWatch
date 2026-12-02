import { TestBed } from '@angular/core/testing';
import { SavedLocation } from './saved-location';

describe('SavedLocation', () => {
  let service: SavedLocation;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(SavedLocation);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});
