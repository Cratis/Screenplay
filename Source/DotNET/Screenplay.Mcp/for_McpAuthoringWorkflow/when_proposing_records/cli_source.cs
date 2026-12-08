// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

// Source captured with cratis screenplay scaffold records --dry-run (CLI 3.172.0).
static class cli_source
{
    internal const string Room = """
        command reads protected

        concept RoomId : Uuid

        module Rooms
          form EditRoomForm for EditRoom
            populate from item
          feature Rooms
            slice StateChange AddRoom
              command AddRoom
                id RoomId generated identifier
                name String
                // Add business rules here
                produces RoomAdded
                  for id
                  name = name
                returns id
              event RoomAdded
                name String
              specification AddsRoom
                when AddRoom
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                then RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                then returns "11111111-1111-4111-8111-111111111111"
            slice StateChange EditRoom
              command EditRoom
                id RoomId identifier
                name String
                // Add business rules here
                reads Room
                produces RoomEdited
                  for id
                  name = name
              event RoomEdited
                name String
              specification EditsRoom
                given RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                when EditRoom
                  id = "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
                then RoomEdited
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
              specification RefusesToEditAMissingRoom
                when EditRoom
                  id = "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
                then error
            slice StateChange RemoveRoom
              command RemoveRoom
                id RoomId identifier
                // Add business rules here
                reads Room
                produces RoomRemoved
                  for id
              event RoomRemoved
              specification RemovesRoom
                given RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                when RemoveRoom
                  id = "11111111-1111-4111-8111-111111111111"
                then RoomRemoved
                  for "11111111-1111-4111-8111-111111111111"
              specification RefusesToRemoveAMissingRoom
                when RemoveRoom
                  id = "11111111-1111-4111-8111-111111111111"
                then error
            slice StateView Rooms
              readmodel Room
                id RoomId key
                name String
              projection RoomProjection => Room
                from RoomAdded
                  id = $eventSourceId
                  name = name
                from RoomEdited
                  name = name
                remove with RoomRemoved
              query AllRooms => observable Room[]
              query RoomById => Room optional
                by id RoomId
              screen Rooms
                title "Rooms"
                data Room[] via query AllRooms
                action AddRoom for screen
                  label "Add room"
                action EditRoom for item
                  label "Edit room"
                  with id from item.id
                action RemoveRoom for item
                  label "Remove room"
                  with id from item.id
                table Room
                  column name label "Name"
              specification ShowsRoom
                given RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                then query RoomById
                  arguments
                    id = "11111111-1111-4111-8111-111111111111"
                  result
                    id = "11111111-1111-4111-8111-111111111111"
                    name = "Name 1"
        """ + "\n";

    internal const string RoomType = """
        command reads protected

        concept RoomTypeId : Uuid

        module RoomTypes
          form EditRoomTypeForm for EditRoomType
            populate from item
          feature RoomTypes
            slice StateChange AddRoomType
              command AddRoomType
                id RoomTypeId generated identifier
                name String
                // Add business rules here
                produces RoomTypeAdded
                  for id
                  name = name
                returns id
              event RoomTypeAdded
                name String
              specification AddsRoomType
                when AddRoomType
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                then RoomTypeAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                then returns "11111111-1111-4111-8111-111111111111"
            slice StateChange EditRoomType
              command EditRoomType
                id RoomTypeId identifier
                name String
                // Add business rules here
                reads RoomType
                produces RoomTypeEdited
                  for id
                  name = name
              event RoomTypeEdited
                name String
              specification EditsRoomType
                given RoomTypeAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                when EditRoomType
                  id = "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
                then RoomTypeEdited
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
              specification RefusesToEditAMissingRoomType
                when EditRoomType
                  id = "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
                then error
            slice StateChange RemoveRoomType
              command RemoveRoomType
                id RoomTypeId identifier
                // Add business rules here
                reads RoomType
                produces RoomTypeRemoved
                  for id
              event RoomTypeRemoved
              specification RemovesRoomType
                given RoomTypeAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                when RemoveRoomType
                  id = "11111111-1111-4111-8111-111111111111"
                then RoomTypeRemoved
                  for "11111111-1111-4111-8111-111111111111"
              specification RefusesToRemoveAMissingRoomType
                when RemoveRoomType
                  id = "11111111-1111-4111-8111-111111111111"
                then error
            slice StateView RoomTypes
              readmodel RoomType
                id RoomTypeId key
                name String
              projection RoomTypeProjection => RoomType
                from RoomTypeAdded
                  id = $eventSourceId
                  name = name
                from RoomTypeEdited
                  name = name
                remove with RoomTypeRemoved
              query AllRoomTypes => observable RoomType[]
              query RoomTypeById => RoomType optional
                by id RoomTypeId
              screen RoomTypes
                title "Room types"
                data RoomType[] via query AllRoomTypes
                action AddRoomType for screen
                  label "Add room type"
                action EditRoomType for item
                  label "Edit room type"
                  with id from item.id
                action RemoveRoomType for item
                  label "Remove room type"
                  with id from item.id
                table RoomType
                  column name label "Name"
              specification ShowsRoomType
                given RoomTypeAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                then query RoomTypeById
                  arguments
                    id = "11111111-1111-4111-8111-111111111111"
                  result
                    id = "11111111-1111-4111-8111-111111111111"
                    name = "Name 1"
        """ + "\n";

    internal const string RoomWithReference = """
        concept RoomId : Uuid

        module Rooms
          form EditRoomForm for EditRoom
            populate from item
            field roomTypeId
              choose from query AllRoomTypes show name
          form AddRoomForm for AddRoom
            field roomTypeId
              choose from query AllRoomTypes show name
          feature Rooms
            slice StateChange AddRoom
              command AddRoom
                id RoomId generated identifier
                name String
                capacity Int
                price Decimal
                active Bool
                day Date
                stamp DateTime
                other Uuid
                roomTypeId RoomTypeId
                // Add business rules here
                produces RoomAdded
                  for id
                  name = name
                  capacity = capacity
                  price = price
                  active = active
                  day = day
                  stamp = stamp
                  other = other
                  roomTypeId = roomTypeId
                returns id
              event RoomAdded
                name String
                capacity Int
                price Decimal
                active Bool
                day Date
                stamp DateTime
                other Uuid
                roomTypeId RoomTypeId
              specification AddsRoom
                when AddRoom
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                  capacity = 1
                  price = 1.5
                  active = true
                  day = "2024-01-01"
                  stamp = "2024-01-01T00:00:00Z"
                  other = "11111111-1111-4111-8111-111111111111"
                  roomTypeId = "22222222-2222-4222-8222-222222222222"
                then RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                  capacity = 1
                  price = 1.5
                  active = true
                  day = "2024-01-01"
                  stamp = "2024-01-01T00:00:00Z"
                  other = "11111111-1111-4111-8111-111111111111"
                  roomTypeId = "22222222-2222-4222-8222-222222222222"
                then returns "11111111-1111-4111-8111-111111111111"
            slice StateChange EditRoom
              command EditRoom
                id RoomId identifier
                name String
                capacity Int
                price Decimal
                active Bool
                day Date
                stamp DateTime
                other Uuid
                roomTypeId RoomTypeId
                // Add business rules here
                reads Room
                produces RoomEdited
                  for id
                  name = name
                  capacity = capacity
                  price = price
                  active = active
                  day = day
                  stamp = stamp
                  other = other
                  roomTypeId = roomTypeId
              event RoomEdited
                name String
                capacity Int
                price Decimal
                active Bool
                day Date
                stamp DateTime
                other Uuid
                roomTypeId RoomTypeId
              specification EditsRoom
                given RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                  capacity = 1
                  price = 1.5
                  active = true
                  day = "2024-01-01"
                  stamp = "2024-01-01T00:00:00Z"
                  other = "11111111-1111-4111-8111-111111111111"
                  roomTypeId = "22222222-2222-4222-8222-222222222222"
                when EditRoom
                  id = "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
                  capacity = 2
                  price = 2.5
                  active = false
                  day = "2024-01-02"
                  stamp = "2024-01-02T00:00:00Z"
                  other = "22222222-2222-4222-8222-222222222222"
                  roomTypeId = "33333333-3333-4333-8333-333333333333"
                then RoomEdited
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
                  capacity = 2
                  price = 2.5
                  active = false
                  day = "2024-01-02"
                  stamp = "2024-01-02T00:00:00Z"
                  other = "22222222-2222-4222-8222-222222222222"
                  roomTypeId = "33333333-3333-4333-8333-333333333333"
              specification RefusesToEditAMissingRoom
                when EditRoom
                  id = "11111111-1111-4111-8111-111111111111"
                  name = "Name 2"
                  capacity = 2
                  price = 2.5
                  active = false
                  day = "2024-01-02"
                  stamp = "2024-01-02T00:00:00Z"
                  other = "22222222-2222-4222-8222-222222222222"
                  roomTypeId = "33333333-3333-4333-8333-333333333333"
                then error
            slice StateChange RemoveRoom
              command RemoveRoom
                id RoomId identifier
                // Add business rules here
                reads Room
                produces RoomRemoved
                  for id
              event RoomRemoved
              specification RemovesRoom
                given RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                  capacity = 1
                  price = 1.5
                  active = true
                  day = "2024-01-01"
                  stamp = "2024-01-01T00:00:00Z"
                  other = "11111111-1111-4111-8111-111111111111"
                  roomTypeId = "22222222-2222-4222-8222-222222222222"
                when RemoveRoom
                  id = "11111111-1111-4111-8111-111111111111"
                then RoomRemoved
                  for "11111111-1111-4111-8111-111111111111"
              specification RefusesToRemoveAMissingRoom
                when RemoveRoom
                  id = "11111111-1111-4111-8111-111111111111"
                then error
            slice StateView Rooms
              readmodel Room
                id RoomId key
                name String
                capacity Int
                price Decimal
                active Bool
                day Date
                stamp DateTime
                other Uuid
                roomTypeId RoomTypeId
              projection RoomProjection => Room
                from RoomAdded
                  id = $eventSourceId
                  name = name
                  capacity = capacity
                  price = price
                  active = active
                  day = day
                  stamp = stamp
                  other = other
                  roomTypeId = roomTypeId
                from RoomEdited
                  name = name
                  capacity = capacity
                  price = price
                  active = active
                  day = day
                  stamp = stamp
                  other = other
                  roomTypeId = roomTypeId
                remove with RoomRemoved
              query AllRooms => observable Room[]
              query RoomById => Room optional
                by id RoomId
              query SearchRooms => Room[]
                filter name String optional
                filter roomTypeId RoomTypeId optional
              screen Rooms
                title "Rooms"
                data Room[] via query AllRooms
                action AddRoom for screen
                  label "Add room"
                action EditRoom for item
                  label "Edit room"
                  with id from item.id
                action RemoveRoom for item
                  label "Remove room"
                  with id from item.id
                table Room
                  column name label "Name"
                  column capacity label "Capacity"
                  column price label "Price"
                  column active label "Active"
                  column day label "Day"
                  column stamp label "Stamp"
                  column other label "Other"
                  column roomTypeId label "Room type id"
              specification ShowsRoom
                given RoomAdded
                  for "11111111-1111-4111-8111-111111111111"
                  name = "Name 1"
                  capacity = 1
                  price = 1.5
                  active = true
                  day = "2024-01-01"
                  stamp = "2024-01-01T00:00:00Z"
                  other = "11111111-1111-4111-8111-111111111111"
                  roomTypeId = "22222222-2222-4222-8222-222222222222"
                then query RoomById
                  arguments
                    id = "11111111-1111-4111-8111-111111111111"
                  result
                    id = "11111111-1111-4111-8111-111111111111"
                    name = "Name 1"
                    capacity = 1
                    price = 1.5
                    active = true
                    day = "2024-01-01"
                    stamp = "2024-01-01T00:00:00Z"
                    other = "11111111-1111-4111-8111-111111111111"
                    roomTypeId = "22222222-2222-4222-8222-222222222222"
        """ + "\n";

    internal const string Booking = """
        concept BookingId : Uuid

        module Reservations
          feature Bookings
            slice StateChange AddBooking
              command AddBooking
                id BookingId generated identifier
                title String
                // Add business rules here
                produces BookingAdded
                  for id
                  title = title
                returns id
              event BookingAdded
                title String
              specification AddsBooking
                when AddBooking
                  for "11111111-1111-4111-8111-111111111111"
                  title = "Title 1"
                then BookingAdded
                  for "11111111-1111-4111-8111-111111111111"
                  title = "Title 1"
                then returns "11111111-1111-4111-8111-111111111111"
            slice StateView Bookings
              readmodel Booking
                id BookingId key
                title String
              projection BookingProjection => Booking
                from BookingAdded
                  id = $eventSourceId
                  title = title
              query AllBookings => observable Booking[]
              query BookingById => Booking optional
                by id BookingId
              screen Bookings
                title "Bookings"
                data Booking[] via query AllBookings
                action AddBooking for screen
                  label "Add booking"
                table Booking
                  column title label "Title"
              specification ShowsBooking
                given BookingAdded
                  for "11111111-1111-4111-8111-111111111111"
                  title = "Title 1"
                then query BookingById
                  arguments
                    id = "11111111-1111-4111-8111-111111111111"
                  result
                    id = "11111111-1111-4111-8111-111111111111"
                    title = "Title 1"
        """ + "\n";

    internal const string Category = """
        concept CategoryId : Uuid

        module Categories
          form EditCategoryForm for EditCategory
            populate from item
          feature Categories
            slice StateChange AddCategory
              command AddCategory
                id CategoryId generated identifier
                label String
                // Add business rules here
                produces CategoryAdded
                  for id
                  label = label
                returns id
              event CategoryAdded
                label String
              specification AddsCategory
                when AddCategory
                  for "11111111-1111-4111-8111-111111111111"
                  label = "Label 1"
                then CategoryAdded
                  for "11111111-1111-4111-8111-111111111111"
                  label = "Label 1"
                then returns "11111111-1111-4111-8111-111111111111"
            slice StateChange EditCategory
              command EditCategory
                id CategoryId identifier
                label String
                // Add business rules here
                reads Category
                produces CategoryEdited
                  for id
                  label = label
              event CategoryEdited
                label String
              specification EditsCategory
                given CategoryAdded
                  for "11111111-1111-4111-8111-111111111111"
                  label = "Label 1"
                when EditCategory
                  id = "11111111-1111-4111-8111-111111111111"
                  label = "Label 2"
                then CategoryEdited
                  for "11111111-1111-4111-8111-111111111111"
                  label = "Label 2"
              specification RefusesToEditAMissingCategory
                when EditCategory
                  id = "11111111-1111-4111-8111-111111111111"
                  label = "Label 2"
                then error
            slice StateChange RemoveCategory
              command RemoveCategory
                id CategoryId identifier
                // Add business rules here
                reads Category
                produces CategoryRemoved
                  for id
              event CategoryRemoved
              specification RemovesCategory
                given CategoryAdded
                  for "11111111-1111-4111-8111-111111111111"
                  label = "Label 1"
                when RemoveCategory
                  id = "11111111-1111-4111-8111-111111111111"
                then CategoryRemoved
                  for "11111111-1111-4111-8111-111111111111"
              specification RefusesToRemoveAMissingCategory
                when RemoveCategory
                  id = "11111111-1111-4111-8111-111111111111"
                then error
            slice StateView Categories
              readmodel Category
                id CategoryId key
                label String
              projection CategoryProjection => Category
                from CategoryAdded
                  id = $eventSourceId
                  label = label
                from CategoryEdited
                  label = label
                remove with CategoryRemoved
              query AllCategories => observable Category[]
              query CategoryById => Category optional
                by id CategoryId
              screen Categories
                title "Categories"
                data Category[] via query AllCategories
                action AddCategory for screen
                  label "Add category"
                action EditCategory for item
                  label "Edit category"
                  with id from item.id
                action RemoveCategory for item
                  label "Remove category"
                  with id from item.id
                table Category
                  column label label "Label"
              specification ShowsCategory
                given CategoryAdded
                  for "11111111-1111-4111-8111-111111111111"
                  label = "Label 1"
                then query CategoryById
                  arguments
                    id = "11111111-1111-4111-8111-111111111111"
                  result
                    id = "11111111-1111-4111-8111-111111111111"
                    label = "Label 1"
        """ + "\n";
}
