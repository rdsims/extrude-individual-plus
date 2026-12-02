FeatureScript 2960;
import(path : "onshape/std/geometry.fs", version : "2960.0");
export import(path : "onshape/std/boundingtype.gen.fs", version : "2960.0");
export import(path : "onshape/std/extrudeCommon.fs", version : "2960.0");
IconNamespace::import(path : "37f842dc7b2b915a863a471e/046f08d92b14fe339344e2a7/360e611d55972246e2504e08",
                      version : "fc709424cd45e318cb3c4eb6");

// Inspired by Extrude Individual by Julia Schatz.
annotation {
    "Feature Type Name" : "Extrude Individual Plus",
    "Icon" : IconNamespace::BLOB_DATA,
    "Feature Type Description" : "Extrude selected sketch regions into separate new solid bodies."
}
export const extrudeIndividualPlus = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation {
            "Name" : "Faces and sketch regions to extrude",
            "Filter" : ((AllowFlattenedGeometry.YES && SketchObject.YES && EntityType.FACE) ||
                        (GeometryType.PLANE && AllowFlattenedGeometry.NO && EntityType.FACE)) &&
                        ConstructionObject.NO
        }
        definition.entities is Query;

        extrudeIndividualPlusEndPredicate(definition);
        extrudeIndividualPlusDirectionPredicate(definition);
        extrudeIndividualPlusStartOffsetPredicate(definition);

        if (definition.endBound == BoundingType.BLIND || definition.endBound == BoundingType.THROUGH_ALL)
        {
            annotation { "Name" : "Symmetric" }
            definition.symmetric is boolean;
        }

        annotation { "Name" : "Draft", "UIHint" : ["DISPLAY_SHORT", "FIRST_IN_ROW"] }
        definition.hasDraft is boolean;
        if (definition.hasDraft)
        {
            annotation { "Name" : "Draft angle", "UIHint" : UIHint.DISPLAY_SHORT }
            isAngle(definition.draftAngle, ANGLE_STRICT_90_BOUNDS);

            annotation { "Name" : "Opposite direction", "Column Name" : "Draft opposite direction",
                         "UIHint" : UIHint.OPPOSITE_DIRECTION_CIRCULAR }
            definition.draftPullDirection is boolean;
        }

        if (!isSymmetricExtrude(definition))
        {
            annotation { "Name" : "Second end position", "UIHint" : UIHint.FIRST_IN_ROW }
            definition.hasSecondDirection is boolean;

            annotation { "Group Name" : "Second end position", "Driving Parameter" : "hasSecondDirection",
                         "Collapsed By Default" : false }
            {
                if (definition.hasSecondDirection)
                {
                    annotation { "Name" : "End type", "Column Name" : "Second end type" }
                    definition.secondDirectionBound is BoundingType;

                    annotation { "Name" : "Opposite direction", "Column Name" : "Second opposite direction",
                                 "UIHint" : UIHint.OPPOSITE_DIRECTION, "Default" : true }
                    definition.secondDirectionOppositeDirection is boolean;

                    extrudeIndividualPlusSecondBoundsPredicate(definition);

                    if ((definition.secondDirectionOppositeDirection && !definition.oppositeDirection) ||
                        (!definition.secondDirectionOppositeDirection && definition.oppositeDirection))
                    {
                        annotation { "Name" : "Draft", "Column Name" : "Second draft",
                                     "UIHint" : ["DISPLAY_SHORT", "FIRST_IN_ROW"] }
                        definition.hasSecondDirectionDraft is boolean;
                        if (definition.hasSecondDirectionDraft)
                        {
                            annotation { "Name" : "Draft angle", "Column Name" : "Second draft angle",
                                         "UIHint" : UIHint.DISPLAY_SHORT }
                            isAngle(definition.secondDirectionDraftAngle, ANGLE_STRICT_90_BOUNDS);

                            annotation { "Name" : "Opposite direction",
                                         "Column Name" : "Second draft opposite direction",
                                         "UIHint" : UIHint.OPPOSITE_DIRECTION_CIRCULAR }
                            definition.secondDirectionDraftPullDirection is boolean;
                        }
                    }
                }
            }
        }
    }
    {
        const regions = evaluateQuery(context, definition.entities);
        if (size(regions) == 0)
        {
            throw regenError("Select one or more sketch regions or planar faces.", ["entities"]);
        }

        // Each region uses the standard Extrude feature independently, with only its selected
        // profile replaced.
        var failedExtrudeCount = 0;
        for (var i = 0; i < size(regions); i += 1)
        {
            var extrudeDefinition = definition;
            extrudeDefinition.entities = regions[i];
            extrudeDefinition.domain = OperationDomain.MODEL;
            extrudeDefinition.bodyType = ExtendedToolBodyType.SOLID;
            extrudeDefinition.operationType = NewBodyOperationType.NEW;
            extrudeDefinition.surfaceOperationType = NewSurfaceOperationType.NEW;
            extrudeDefinition.flatOperationType = FlatOperationType.REMOVE;
            extrudeDefinition.surfaceEntities = qUnion([]);
            extrudeDefinition.wallShape = qUnion([]);
            extrudeDefinition.defaultScope = false;
            extrudeDefinition.booleanScope = qUnion([]);
            extrudeDefinition.defaultSurfaceScope = true;
            extrudeDefinition.booleanSurfaceScope = qUnion([]);

            const extrudeId = id + ("regionExtrude" ~ i);
            try silent
            {
                extrude(context, extrudeId, extrudeDefinition);
            }
            catch (extrudeError)
            {
                failedExtrudeCount += 1;
            }
        }

        if (failedExtrudeCount == size(regions))
        {
            throw regenError("Failed to extrude " ~ toString(failedExtrudeCount) ~ " of " ~
                             toString(size(regions)) ~ " selected regions.", ["entities"]);
        }
        else if (failedExtrudeCount > 0)
        {
            reportFeatureWarning(context, id,
                "Failed to extrude " ~ toString(failedExtrudeCount) ~ " of " ~
                toString(size(regions)) ~ " selected regions.");
        }
    });

/** Standard Extrude's end selector, direction toggle, and bounds. */
predicate extrudeIndividualPlusEndPredicate(definition is map)
{
    annotation { "Name" : "End type", "UIHint" : UIHint.REMEMBER_PREVIOUS_VALUE }
    definition.endBound is BoundingType;

    annotation { "Name" : "Opposite direction", "UIHint" : UIHint.OPPOSITE_DIRECTION }
    definition.oppositeDirection is boolean;

    extrudeBoundParametersPredicate(definition);
}

/** Standard Extrude's second-direction bounds, without field tolerancing. */
predicate extrudeIndividualPlusSecondBoundsPredicate(definition is map)
{
    if (definition.secondDirectionBound == BoundingType.BLIND)
    {
        annotation { "Name" : "Depth", "Column Name" : "Second depth" }
        isLength(definition.secondDirectionDepth, LENGTH_BOUNDS);
    }
    else if (definition.secondDirectionBound == BoundingType.UP_TO_SURFACE)
    {
        annotation { "Name" : "Up to face", "Column Name" : "Second up to face",
                     "Filter" : (EntityType.FACE && SketchObject.NO && AllowMeshGeometry.YES) || BodyType.MATE_CONNECTOR,
                     "MaxNumberOfPicks" : 1 }
        definition.secondDirectionBoundEntityFace is Query;
    }
    else if (definition.secondDirectionBound == BoundingType.UP_TO_BODY)
    {
        annotation { "Name" : "Up to surface or part", "Column Name" : "Second up to surface or part",
                     "Filter" : EntityType.BODY && (BodyType.SOLID || BodyType.SHEET) && SketchObject.NO && AllowMeshGeometry.YES,
                     "MaxNumberOfPicks" : 1 }
        definition.secondDirectionBoundEntityBody is Query;
    }
    else if (definition.secondDirectionBound == BoundingType.UP_TO_VERTEX)
    {
        annotation { "Name" : "Up to vertex or mate connector",
                     "Column Name" : "Second up to vertex or mate connector",
                     "Filter" : QueryFilterCompound.ALLOWS_VERTEX,
                     "MaxNumberOfPicks" : 1 }
        definition.secondDirectionBoundEntityVertex is Query;
    }

    if (definition.secondDirectionBound == BoundingType.UP_TO_NEXT ||
        definition.secondDirectionBound == BoundingType.UP_TO_SURFACE ||
        definition.secondDirectionBound == BoundingType.UP_TO_BODY ||
        definition.secondDirectionBound == BoundingType.UP_TO_VERTEX)
    {
        annotation { "Name" : "Offset distance", "Column Name" : "Second direction has offset",
                     "UIHint" : ["DISPLAY_SHORT", "FIRST_IN_ROW"] }
        definition.hasSecondDirectionOffset is boolean;
        if (definition.hasSecondDirectionOffset)
        {
            annotation { "Name" : "Offset distance", "Column Name" : "Second offset distance",
                         "UIHint" : "DISPLAY_SHORT" }
            isLength(definition.secondDirectionOffsetDistance, LENGTH_BOUNDS);

            annotation { "Name" : "Opposite direction",
                         "Column Name" : "Second offset opposite direction",
                         "UIHint" : UIHint.OPPOSITE_DIRECTION }
            definition.secondDirectionOffsetOppositeDirection is boolean;
        }
    }
}

/** Standard Extrude's optional starting offset. */
predicate extrudeIndividualPlusStartOffsetPredicate(definition is map)
{
    annotation { "Name" : "Starting offset" }
    definition.startOffset is boolean;

    if (definition.startOffset)
    {
        annotation { "Group Name" : "Starting offset", "Driving Parameter" : "startOffset",
                     "Collapsed By Default" : false }
        {
            annotation { "Name" : "Starting offset bound" }
            definition.startOffsetBound is StartOffsetType;

            if (definition.startOffsetBound == StartOffsetType.BLIND)
            {
                annotation { "Name" : "Depth", "Column Name" : "Starting offset depth" }
                isLength(definition.startOffsetDistance, LENGTH_BOUNDS);

                annotation { "Name" : "Opposite direction",
                             "Column Name" : "Starting offset opposite direction",
                             "UIHint" : UIHint.OPPOSITE_DIRECTION }
                definition.startOffsetOppositeDirection is boolean;
            }
            else
            {
                annotation {
                    "Name" : "Entity",
                    "Filter" : (GeometryType.PLANE && EntityType.FACE) || EntityType.EDGE ||
                               EntityType.VERTEX || BodyType.MATE_CONNECTOR,
                    "MaxNumberOfPicks" : 1
                }
                definition.startOffsetEntity is Query;
            }
        }
    }
}

/** Standard Extrude's optional direction reference. */
predicate extrudeIndividualPlusDirectionPredicate(definition is map)
{
    annotation { "Name" : "Direction" }
    definition.hasExtrudeDirection is boolean;

    if (definition.hasExtrudeDirection)
    {
        annotation { "Group Name" : "Direction", "Driving Parameter" : "hasExtrudeDirection",
                     "Collapsed By Default" : false }
        {
            annotation { "Name" : "Extrude direction",
                         "Filter" : QueryFilterCompound.ALLOWS_DIRECTION || BodyType.MATE_CONNECTOR,
                         "MaxNumberOfPicks" : 1 }
            definition.extrudeDirection is Query;
        }
    }
}
