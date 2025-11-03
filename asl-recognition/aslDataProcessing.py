import matplotlib.pyplot as plt
import pickle
import numpy as np
from sklearn.model_selection import train_test_split
from scipy.spatial.distance import pdist, squareform
import tensorflow as tf
from tensorflow.keras.models import Sequential
from tensorflow.keras.layers import Dense, Dropout
from tensorflow.keras.utils import to_categorical

with open('./data-full.pkl', 'rb') as file:
    data = pickle.load(file)
labels = data['labels']
landmarks = data['landmarks']
# words mapping to label numbers
label_mapping = data['label_mapping']
landmarks = np.array(landmarks, dtype='float32')

def normalize_landmarks(landmarks):
    """
    Normalize landmarks relative to the wrist (landmark 0).
    Input: landmarks of shape (21, 3)
    Output: normalized landmarks of shape (21, 2) or (21, 3)
    """
    # Set the wrist (index 0) as the origin
    origin = landmarks[0]
    normalized = landmarks - origin
    return normalized

def scale_landmarks(landmarks):
    """
    Scale landmarks to be invariant to hand size.
    Input: landmarks of shape (21, 3)
    Output: scaled landmarks of shape (21, 3)
    """
    max_distance = np.max(np.linalg.norm(landmarks - landmarks[0], axis=1))
    scaled = landmarks / max_distance
    return scaled

# we do this to focus on the relationship between landmarks
def compute_pairwise_distances(landmarks):
    """
    Compute pairwise distances between landmarks.
    Input: landmarks of shape (21, 3)
    Output: pairwise distance vector of shape (210,)
    """
    distances = pdist(landmarks, metric='euclidean')  # Condensed form
    return distances  # Shape: (210,)

def normalize_orientation(landmarks):
    """
    Rotate landmarks to align hand orientation.
    Input: landmarks of shape (21, 3)
    Output: orientation-aligned landmarks of shape (21, 3)
    """
    wrist = landmarks[0]
    index_finger = landmarks[5]
    
    # Compute wrist-to-index vector
    direction = index_finger - wrist
    angle = np.arctan2(direction[1], direction[0])  # Compute angle with x-axis
    
    # Rotation matrix
    rotation_matrix = np.array([
        [np.cos(-angle), -np.sin(-angle)],
        [np.sin(-angle), np.cos(-angle)]
    ])
    
    # Rotate landmarks (only x and y)
    landmarks[:, :2] = (landmarks[:, :2] - wrist[:2]) @ rotation_matrix.T
    return landmarks

# Preprocess landmarks
def preprocess_landmarks(landmarks):
    normalized = np.array([normalize_landmarks(sample) for sample in landmarks])
    scaled = np.array([scale_landmarks(sample) for sample in normalized])
    """
    Normalizing orientation made sense at first, but there are several letters
    that are not shape invariant and instead rely on rotation. There still may be
    something here to generalize shapes.
    """
    #oriented = np.array([normalize_orientation(sample) for sample in scaled])
    pairwise_features = np.array([compute_pairwise_distances(sample).flatten() for sample in scaled])
    return pairwise_features
# features.shape => (n_samples, 210)
features = preprocess_landmarks(landmarks)

# Split into training and validation sets
X_train, X_val, y_train, y_val = train_test_split(
    features,
    labels,
    test_size=0.2,
    random_state=42,
    # balance test size to make sure every letter is involved
    stratify=labels
)

# One-hot encode the labels for neural network training
num_classes = len(np.unique(y_train))
y_train_categorical = to_categorical(y_train, num_classes)
y_val_categorical = to_categorical(y_val, num_classes)

# Define a simple feed-forward neural network
model = Sequential([
    Dense(128, activation='relu', input_shape=(X_train.shape[1],)),
    Dropout(0.3),
    Dense(64, activation='relu'),
    Dropout(0.3),
    Dense(num_classes, activation='softmax')
])

# Compile the model
model.compile(optimizer='adam', 
              loss='categorical_crossentropy', 
              metrics=['accuracy'])

# Train the model
history = model.fit(X_train, y_train_categorical, 
                    epochs=30, 
                    batch_size=32, 
                    validation_data=(X_val, y_val_categorical))

# Evaluate the model
loss, accuracy = model.evaluate(X_val, y_val_categorical)
print(f"Validation Accuracy: {accuracy:.2f}")

# Save the model
model.save('sign_language_model.h5')
